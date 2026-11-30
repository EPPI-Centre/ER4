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
using Csla.DataPortalClient;
using System.IO;
using static Csla.Security.MembershipIdentity;
using System.Net;

#if!SILVERLIGHT
using System.Data.SqlClient;
using BusinessLibrary.Data;
using Csla.Data;
using BusinessLibrary.Security;
using Azure.Storage.Blobs;
using BusinessLibrary.BusinessClasses;
#endif

namespace BusinessLibrary.BusinessClasses
{
    [Serializable]
    public class Investigate : BusinessBase<Investigate>
    {
#if SILVERLIGHT
    public Investigate() { }

        
#else
        public Investigate() { }
#endif


        public static readonly PropertyInfo<int> InvestigateIdProperty =
    RegisterProperty<int>(new PropertyInfo<int>("InvestigateId", "InvestigateId"));
        public int InvestigateId
        {
            get { return GetProperty(InvestigateIdProperty); }
        }

        public static readonly PropertyInfo<int> ReviewIdProperty =
            RegisterProperty<int>(new PropertyInfo<int>("ReviewId", "ReviewId"));
        public int ReviewId
        {
            get { return GetProperty(ReviewIdProperty); }
        }

        public static readonly PropertyInfo<int> ContactIdProperty =
            RegisterProperty<int>(new PropertyInfo<int>("ContactId", "ContactId"));
        public int ContactId
        {
            get { return GetProperty(ContactIdProperty); }
        }

        public static readonly PropertyInfo<string> ReportNameProperty =
            RegisterProperty<string>(new PropertyInfo<string>("ReportName", "ReportName"));
        public string ReportName
        {
            get { return GetProperty(ReportNameProperty); }
            set { SetProperty(ReportNameProperty, value); }
        }
        

        public static readonly PropertyInfo<DateTime> CreatedOnProperty =
            RegisterProperty<DateTime>(new PropertyInfo<DateTime>("CreatedOn", "CreatedOn"));
        public DateTime CreatedOn
        {
            get { return GetProperty(CreatedOnProperty); }
        }

        public static readonly PropertyInfo<int> NItemsProperty =
            RegisterProperty<int>(new PropertyInfo<int>("NItems", "NItems"));
        public int NItems
        {
            get { return GetProperty(NItemsProperty); }
            set { SetProperty(NItemsProperty, value); }

        }

        public static readonly PropertyInfo<string> ReportDisplayProperty =
            RegisterProperty<string>(new PropertyInfo<string>("ReportDisplay", "ReportDisplay"));
        public string ReportDisplay
        {
            get { return GetProperty(ReportDisplayProperty); }
            set { SetProperty(ReportDisplayProperty, value); }
        }

        public static readonly PropertyInfo<string> ReportSaveProperty =
            RegisterProperty<string>(new PropertyInfo<string>("ReportSave", "ReportSave"));
        public string ReportSave
        {
            get { return GetProperty(ReportSaveProperty); }
            set { SetProperty(ReportSaveProperty, value); }
        }
        public static readonly PropertyInfo<string> RobotNameProperty = RegisterProperty<string>(new PropertyInfo<string>("RobotName", "RobotName"));
        public string RobotName
        {
            get { return GetProperty(RobotNameProperty); }
            set { SetProperty(RobotNameProperty, value); }
        }
        public static readonly PropertyInfo<string> ContactNameProperty =
            RegisterProperty<string>(new PropertyInfo<string>("ContactName", "ContactName"));
        public string ContactName
        {
            get { return GetProperty(ContactNameProperty); }
            set { SetProperty(ContactNameProperty, value); }
        }

        //protected override void AddAuthorizationRules()
        //{
        //    //string[] canWrite = new string[] { "AdminUser", "RegularUser" };
        //    //string[] canRead = new string[] { "AdminUser", "RegularUser", "ReadOnlyUser" };
        //    //string[] admin = new string[] { "AdminUser" };
        //    //AuthorizationRules.AllowCreate(typeof(Investigate), admin);
        //    //AuthorizationRules.AllowDelete(typeof(Investigate), admin);
        //    //AuthorizationRules.AllowEdit(typeof(Investigate), canWrite);
        //    //AuthorizationRules.AllowGet(typeof(Investigate), canRead);

        //    //AuthorizationRules.AllowRead(InvestigateIdProperty, canRead);
        //    //AuthorizationRules.AllowRead(ReviewIdProperty, canRead);

        //    ////AuthorizationRules.AllowWrite(NameProperty, canWrite);
        //}

        protected override void AddBusinessRules()
        {
            //ValidationRules.AddRule(Csla.Validation.CommonRules.MaxValue<decimal>, new Csla.Validation.CommonRules.MaxValueRuleArgs<decimal>(ReviewCodeSetFte1Property, 1));
            //ValidationRules.AddRule(Csla.Validation.CommonRules.StringRequired, new Csla.Validation.RuleArgs(ReviewCodeSetNameProperty));
            //ValidationRules.AddRule(Csla.Validation.CommonRules.StringMaxLength, new Csla.Validation.CommonRules.MaxLengthRuleArgs(ReviewCodeSetNameProperty, 20));
        }

#if !SILVERLIGHT

        protected void DataPortal_Fetch(SingleCriteria<Investigate, int> criteria)
        {
            ReviewerIdentity ri = Csla.ApplicationContext.User.Identity as ReviewerIdentity;
            using (SqlConnection connection = new SqlConnection(DataConnection.ConnectionString))
            {
                connection.Open();
                using (SqlCommand command = new SqlCommand("st_Investigate", connection))
                {
                    command.CommandType = System.Data.CommandType.StoredProcedure;
                    command.Parameters.Add(new SqlParameter("@INVESTIGATE_ID", criteria.Value));
                    command.Parameters.Add(new SqlParameter("@REVIEW_ID", ri.ReviewId));
                    using (Csla.Data.SafeDataReader reader = new Csla.Data.SafeDataReader(command.ExecuteReader()))
                    {
                        if (reader.Read())
                        {
                            LoadProperty<int>(InvestigateIdProperty, reader.GetInt32("INVESTIGATE_ID"));
                            LoadProperty<int>(ReviewIdProperty, reader.GetInt32("REVIEW_ID"));
                            LoadProperty<string>(ContactNameProperty, reader.GetString("CONTACT_NAME"));
                            LoadProperty<string>(ReportNameProperty, reader.GetString("REPORT_NAME"));
                            LoadProperty<DateTime>(CreatedOnProperty, reader.GetDateTime("CREATED_ON"));
                            LoadProperty<int>(NItemsProperty, reader.GetInt32("N_ITEMS"));
                            LoadProperty<string>(ReportDisplayProperty, reader.GetString("REPORT_DISPLAY"));
                            LoadProperty<string>(ReportSaveProperty, reader.GetString("REPORT_SAVE"));
                            LoadProperty<string>(RobotNameProperty, reader.GetString("ROBOT_NAME"));
                        }
                    }
                }
                connection.Close();
            }
        }
        protected override void DataPortal_Insert()
        {
            ReviewerIdentity ri = Csla.ApplicationContext.User.Identity as ReviewerIdentity;
            LoadProperty(ReviewIdProperty, ri.ReviewId);
            using (SqlConnection connection = new SqlConnection(DataConnection.ConnectionString))
            {
                connection.Open();
                using (SqlCommand command = new SqlCommand("st_InvestigateCreate", connection))
                {
                    command.CommandType = System.Data.CommandType.StoredProcedure;
                    command.Parameters.Add(new SqlParameter("@REVIEW_ID", ri.ReviewId));
                    command.Parameters.Add(new SqlParameter("@CONTACT_NAME", ri.Name));
                    command.Parameters.Add(new SqlParameter("@REPORT_NAME", ReadProperty(ReportNameProperty)));
                    command.Parameters.Add(new SqlParameter("@ROBOT_NAME", ReadProperty(RobotNameProperty)));
                    command.Parameters.Add(new SqlParameter("@N_ITEMS", ReadProperty(NItemsProperty)));
                    command.Parameters.Add(new SqlParameter("@REPORT_DISPLAY", ReadProperty(ReportDisplayProperty)));
                    command.Parameters.Add(new SqlParameter("@REPORT_SAVE", ReadProperty(ReportSaveProperty)));
                    var newId = command.Parameters.Add("@NEW_INVESTIGATE_ID", System.Data.SqlDbType.Int);
                    newId.Direction = System.Data.ParameterDirection.Output;

                    command.ExecuteNonQuery();
                    if (newId.Value == DBNull.Value)
                        throw new InvalidOperationException("st_InvestigateCreate did not return a new INVESTIGATE_ID.");

                    LoadProperty(InvestigateIdProperty, Convert.ToInt32(newId.Value));
                }
                connection.Close();
            }
        }

        protected override void DataPortal_Update()
        {
            ReviewerIdentity ri = Csla.ApplicationContext.User.Identity as ReviewerIdentity;
            using (SqlConnection connection = new SqlConnection(DataConnection.ConnectionString))
            {
                connection.Open();
                //using (SqlCommand command = new SqlCommand("st_ReviewUpdate", connection))
                using (SqlCommand command = new SqlCommand("st_InvestigateUpdate", connection))
                {
                    command.CommandType = System.Data.CommandType.StoredProcedure;
                    command.Parameters.Add(new SqlParameter("@REVIEW_ID", ri.ReviewId));
                    command.Parameters.Add(new SqlParameter("@INVESTIGATE_ID", ReadProperty(InvestigateIdProperty)));
                    command.Parameters.Add(new SqlParameter("@REPORT_NAME", ReadProperty(ReportNameProperty)));
                    command.Parameters.Add(new SqlParameter("@REPORT_DISPLAY", ReplaceMarkedTitle(ReportDisplay, ReportName)));
                    command.Parameters.Add(new SqlParameter("@REPORT_SAVE", ReplaceMarkedTitle(ReportSave, ReportName)));
                    command.ExecuteNonQuery();
                }
                connection.Close();
            }
        }

        private static string ReplaceMarkedTitle(string html, string title)
        {
            const string startMarker = "<!--INVESTIGATE_TITLE_START-->";
            const string endMarker = "<!--INVESTIGATE_TITLE_END-->";

            int start = html.IndexOf(startMarker, StringComparison.Ordinal);
            if (start < 0)
                throw new InvalidOperationException("Report title start marker was not found.");

            int titleStart = start + startMarker.Length;
            int end = html.IndexOf(endMarker, titleStart, StringComparison.Ordinal);
            if (end < 0)
                throw new InvalidOperationException("Report title end marker was not found.");

            return html.Substring(0, titleStart)
                + WebUtility.HtmlEncode(title ?? string.Empty)
                + html.Substring(end);
        }

        protected override void DataPortal_DeleteSelf()
        {
            ReviewerIdentity ri = Csla.ApplicationContext.User.Identity as ReviewerIdentity;
            using (SqlConnection connection = new SqlConnection(DataConnection.ConnectionString))
            {
                connection.Open();
                using (SqlCommand command = new SqlCommand("st_InvestigateDelete", connection))
                {
                    command.CommandType = System.Data.CommandType.StoredProcedure;
                    command.Parameters.Add(new SqlParameter("@INVESTIGATE_ID", ReadProperty(InvestigateIdProperty)));
                    command.Parameters.Add(new SqlParameter("@REVIEW_ID", ri.ReviewId));
                    command.ExecuteNonQuery();
                }
                connection.Close();
            }
        }

        protected void DataPortal_Delete(SingleCriteria<Investigate, int> criteria)
        {
            ReviewerIdentity ri = Csla.ApplicationContext.User.Identity as ReviewerIdentity;

            using (SqlConnection connection = new SqlConnection(DataConnection.ConnectionString))
            {
                connection.Open();
                using (SqlCommand command = new SqlCommand("st_InvestigateDelete", connection))
                {
                    command.CommandType = System.Data.CommandType.StoredProcedure;
                    command.Parameters.Add(new SqlParameter("@INVESTIGATE_ID", criteria.Value));
                    command.Parameters.Add(new SqlParameter("@REVIEW_ID", ri.ReviewId));
                    command.ExecuteNonQuery();
                }
                connection.Close();
            }
        }
        internal static Investigate GetInvestigate(SafeDataReader reader)
        {
            Investigate returnValue = new Investigate();
            returnValue.LoadProperty<int>(InvestigateIdProperty, reader.GetInt32("INVESTIGATE_ID"));
            returnValue.LoadProperty<int>(ReviewIdProperty, reader.GetInt32("REVIEW_ID"));
            returnValue.LoadProperty<string>(ContactNameProperty, reader.GetString("CONTACT_NAME"));
            returnValue.LoadProperty<string>(ReportNameProperty, reader.GetString("REPORT_NAME"));
            returnValue.LoadProperty<DateTime>(CreatedOnProperty, reader.GetDateTime("CREATED_ON"));
            returnValue.LoadProperty<int>(NItemsProperty, reader.GetInt32("N_ITEMS"));
            returnValue.LoadProperty<string>(ReportDisplayProperty, reader.GetString("REPORT_DISPLAY"));
            returnValue.LoadProperty<string>(ReportSaveProperty, reader.GetString("REPORT_SAVE"));
            returnValue.LoadProperty<string>(RobotNameProperty, reader.GetString("ROBOT_NAME"));
            returnValue.MarkOld();
            return returnValue;
        }

#endif

    }
}
