using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Csla;
using Csla.Security;
using Csla.Core;
using Csla.Serialization;
using Csla.Silverlight;
//using Csla.Validation;
using System.ComponentModel;
using Csla.DataPortalClient;
using System.Threading;
using AngleSharp.Dom;


#if!SILVERLIGHT
using System.Data.SqlClient;
using BusinessLibrary.Data;
using BusinessLibrary.Security;
#endif

namespace BusinessLibrary.BusinessClasses
{
    [Serializable]
    public class ODSImportTurtleCommand : CommandBase<ODSImportTurtleCommand>
    {
        public ODSImportTurtleCommand() { }

        private string _turtleFile = "";
        public ODSImportTurtleCommand(string turtleFile) {
            _turtleFile = turtleFile;
        }

        protected override void OnGetState(Csla.Serialization.Mobile.SerializationInfo info, Csla.Core.StateMode mode)
        {
            base.OnGetState(info, mode);
            info.AddValue("_turtleFile", _turtleFile);
        }
        protected override void OnSetState(Csla.Serialization.Mobile.SerializationInfo info, Csla.Core.StateMode mode)
        {
            _turtleFile = info.GetValue<string>("_turtleFile");
        }


#if !SILVERLIGHT

        protected override void DataPortal_Execute()
        {
            ReviewerIdentity ri = Csla.ApplicationContext.User.Identity as ReviewerIdentity;
            if (_turtleFile == "")
            {
                return;
            }
            GetOrCreateReviewSet();
        }
        public ReviewSet GetOrCreateReviewSet()
        {
            try
            {
                string vocab = FetchVocabulary(_turtleFile).GetAwaiter().GetResult();
                IReadOnlyList<VocabularyNode> roots = SkosTreeBuilder.Build(vocab);
                if (roots.Count == 0)
                    throw new InvalidOperationException("The Turtle file contains no importable SKOS concepts or schemes.");
                ReviewSet rs = ReviewSet.GetReviewSetFromExtURLAndReviewId(_turtleFile);
                if (rs == null)
                {
                    ReviewerIdentity ri = Csla.ApplicationContext.User.Identity as ReviewerIdentity;
                    rs = ReviewSet.NewReviewSet();
                    rs.SetName = "Vocabulary from evidence repository"; // in due course the vocabulary name will be found in the turtle file
                    rs.SetDescription = "This vocabulary is sourced from the evidence repository";
                    rs.UserCanEditURLs = false;
                    rs.CodingIsFinal = true;
                    rs.SetTypeId = 3;
                    rs.ReviewId = ri.ReviewId;
                    rs.SetOrder = -1; // i.e. the stored procedure will set the order to the next available number
                    rs.ExtURL = _turtleFile;
                    rs.ExtType = "Vocabulary from evidence repository";
                    rs = rs.Save();
                    AddAttributesToNewCodeSet(rs, roots);
                }
                return rs;
            }
            catch
            {
                return null;
            }
        }

        private bool AddAttributesToNewCodeSet(ReviewSet rs, IReadOnlyList<VocabularyNode> roots)
        {
            ReviewerIdentity ri = Csla.ApplicationContext.User.Identity as ReviewerIdentity;

            SaveAttributes(roots, null, rs, ri);
            ReviewSet.ReviewSetFromDBCommonPart(rs);
            return true;
        }
        private void SaveAttributes(IEnumerable<VocabularyNode> nodes, AttributeSet? parent, ReviewSet rs, ReviewerIdentity ri)
        {
            int order = 1;

            foreach (var node in nodes)
            {
                AttributeSet a = new AttributeSet
                {
                    SetId = rs.SetId,
                    ParentAttributeId = parent != null ? parent.AttributeId : 0,
                    AttributeTypeId = node.IsConceptScheme ? 1 : 2,
                    AttributeSetDescription = node.Definition != null ? node.Definition : "",
                    AttributeOrder = order,
                    AttributeName = node.Label,
                    AttributeDescription = node.Definition != null ? node.Definition : "",
                    ExtURL = node.Uri,
                    ExtType = node.IsConceptScheme ? "Concept Scheme" : "Concept",
                    IsExclusive = false, // I have no idea what an exclusive attribute is!
                    ContactId = ri.UserId,
                    OriginalAttributeID = 0,
                    OldestKnownId = 0
                };

                // Save item and obtain its new object.
                a = a.Save();
                if (parent == null)
                {
                    if (rs.Attributes == null)
                    {
                        rs.Attributes = new AttributeSetList();
                    }
                    rs.Attributes.Add(a);
                }
                else
                {
                    if (parent.Attributes == null)
                    {
                        parent.Attributes = new AttributeSetList();
                    }
                    parent.Attributes.Add(a);
                }
                order++;

                // Every child is a direct child of this node.
                SaveAttributes(node.Children, a, rs, ri);
            }
        }
        
        //private async Task<string> FetchVocabulary(string uri)
        //{
        //    using var http = new HttpClient();
        //    var response = await http.GetAsync(uri);
        //    var body = await response.Content.ReadAsStringAsync();

        //    if (!response.IsSuccessStatusCode)
        //    {
        //        // but we could handle explicitly
        //        throw new InvalidOperationException($"Evidence Repository get vocab call failed: {(int)response.StatusCode} {body}");
        //    }
        //    return body;
        //}
        // Below is a version of FetchVocabulary that does some basic validation of the URI and handles exceptions more gracefully, providing clearer error messages. (GPT-6-Luna)
        public static async Task<string> FetchVocabulary(string uri)
        {
            if (!Uri.TryCreate(uri, UriKind.Absolute, out var vocabularyUri) ||
                (vocabularyUri.Scheme != Uri.UriSchemeHttps &&
                 vocabularyUri.Scheme != Uri.UriSchemeHttp))
            {
                throw new InvalidOperationException("The vocabulary URI is invalid or uses an unsupported scheme.");
            }

            try
            {
                using var http = new HttpClient();
                using var response = await http.GetAsync(vocabularyUri);
                string body = await response.Content.ReadAsStringAsync();

                if (!response.IsSuccessStatusCode)
                {
                    throw new InvalidOperationException(
                        $"Evidence Repository vocabulary request failed with HTTP " +
                        $"{(int)response.StatusCode} ({response.ReasonPhrase}).");
                }

                return body;
            }
            catch (TaskCanceledException ex)
            {
                throw new InvalidOperationException("Evidence Repository vocabulary request timed out.", ex);
            }
            catch (HttpRequestException ex)
            {
                throw new InvalidOperationException(
                    "Evidence Repository vocabulary request could not be completed.", ex);
            }
        }




        


























#endif
    }
}
