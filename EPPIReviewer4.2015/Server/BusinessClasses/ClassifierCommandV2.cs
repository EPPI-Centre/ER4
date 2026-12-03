using System;
using Csla;


#if !SILVERLIGHT
using System.Data.SqlClient;
using BusinessLibrary.Data;
using BusinessLibrary.Security;
using System.Text.RegularExpressions;
using Microsoft.Azure.Management.DataFactory;
using Microsoft.IdentityModel.Clients.ActiveDirectory;
using Microsoft.Rest;
using System.Data;
using System.Reflection.Metadata.Ecma335;
using Microsoft.VisualStudio.Web.CodeGenerators.Mvc.Templates.BlazorIdentity.Pages;
using Newtonsoft.Json;
using Microsoft.Azure.Management.DataLake.Analytics.Models;
using static System.Runtime.InteropServices.JavaScript.JSType;
using Azure.Storage.Blobs.Models;
using AngleSharp.Dom;
using System.Text;
using Azure.Storage.Blobs;
using static System.Reflection.Metadata.BlobBuilder;







#if (!CSLA_NETCORE)
using Microsoft.VisualBasic.FileIO;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.IO;
using System.Linq;
#else
using System.Net.Http.Json;
#endif


#endif

namespace BusinessLibrary.BusinessClasses
{
    [Serializable]
    public class ClassifierCommandV2 : LongLastingFireAndForgetCommand<ClassifierCommandV2>, iResumableLongLastingTask
    {

        public ClassifierCommandV2() { }
        // variables for training the classifier
        private string _title = "";
        private string _mlModelName = "";
        private Int64 _attributeIdOn;
        private Int64 _attributeIdNotOn;
        private Int64 _attributeIdClassifyTo;
        private int _sourceId;
        private string _prompts;

        // variables for applying the classifier
        private int _classifierId = -1;

        private string _returnMessage = "";

        public ClassifierCommandV2(string title, Int64 attributeIdOn, Int64 attributeIdNotOn,
            Int64 attributeIdClassifyTo, int classiferId, int sourceId, string mlModelName, string prompts = "")
        {
            _title = title;
            _attributeIdOn = attributeIdOn;
            _attributeIdNotOn = attributeIdNotOn;
            _returnMessage = "Success";
            _classifierId = classiferId;
            _attributeIdClassifyTo = attributeIdClassifyTo;
            _sourceId = sourceId;
            _mlModelName = mlModelName;
            _prompts = prompts;
        }

        public string ReturnMessage
        {
            get
            {
                return _returnMessage;
            }
        }

        public static readonly PropertyInfo<ReviewInfo> RevInfoProperty = RegisterProperty<ReviewInfo>(new PropertyInfo<ReviewInfo>("RevInfo", "RevInfo"));
        public ReviewInfo RevInfo
        {
            get { return ReadProperty(RevInfoProperty); }
            set { LoadProperty(RevInfoProperty, value); }
        }

        public static readonly PropertyInfo<string> ReportBackProperty = RegisterProperty<string>(new PropertyInfo<string>("ReportBack", "ReportBack"));
        public string ReportBack
        {
            get { return ReadProperty(ReportBackProperty); }
            set { LoadProperty(ReportBackProperty, value); }
        }
        public static readonly PropertyInfo<string> ItemIdsProperty = RegisterProperty<string>(new PropertyInfo<string>("ItemIds", "ItemIds"));
        public string ItemIds
        {
            get { return ReadProperty(ItemIdsProperty); }
            set { LoadProperty(ItemIdsProperty, value); }
        }

        protected override void OnGetState(Csla.Serialization.Mobile.SerializationInfo info, Csla.Core.StateMode mode)
        {
            base.OnGetState(info, mode);
            info.AddValue("_title", _title);
            info.AddValue("_mlModelName", _mlModelName);
            info.AddValue("_attributeIdOn", _attributeIdOn);
            info.AddValue("_attributeIdNotOn", _attributeIdNotOn);
            info.AddValue("_returnMessage", _returnMessage);
            info.AddValue("_classifierId", _classifierId);
            info.AddValue("_attributeIdClassifyTo", _attributeIdClassifyTo);
            info.AddValue("_sourceId", _sourceId); // can also be an autoupdate Run ID if this is applying classifiers to an OpenAlex autoupdate
            info.AddValue("_prompts", _prompts);
        }
        protected override void OnSetState(Csla.Serialization.Mobile.SerializationInfo info, Csla.Core.StateMode mode)
        {
            _title = info.GetValue<string>("_title");
            _mlModelName = info.GetValue<string>("_mlModelName");
            _attributeIdOn = info.GetValue<Int64>("_attributeIdOn");
            _attributeIdNotOn = info.GetValue<Int64>("_attributeIdNotOn");
            _returnMessage = info.GetValue<string>("_returnMessage");
            _classifierId = info.GetValue<int>("_classifierId");
            _attributeIdClassifyTo = info.GetValue<Int64>("_attributeIdClassifyTo");
            _sourceId = info.GetValue<int>("_sourceId");
            _prompts = info.GetValue<string>("_prompts");
        }


#if !SILVERLIGHT

        /* *********************************************************************************************
         * ******************************** NEW REFACTORED VERSION**************************************
         * ********************************************************************************************/

        // Filenames and full paths for remote blob storage
        string DataFile = "";
        string ScoresFile = "";
        string PromptsFile = "";
        string VecFile = "";
        string ClfFile = "";
        string LocalFileName = ""; // local temp file for uploading data
        string RemoteFolder = "";
        string RunType = "";
        int ModelReviewId = -1;
        string BatchGuid = "";
        bool OpenAlexAutoUpdate = false;
        bool buildingNewModel = false;
        string itemIdsForPdfFetching = "";
        private readonly List<KeyValuePair<long, string>> ItemIdsAndDois = new List<KeyValuePair<long, string>>();


        protected override void DataPortal_Execute()
        {
            ReviewerIdentity ri = Csla.ApplicationContext.User.Identity as ReviewerIdentity;
            int ReviewId = ri.ReviewId;
            int ContactId = ri.UserId;

            if (_title == "GetPdfs~~")
            {
                // not really doing any classification work, but using ADF for a long-running task
                RunType = "get_pdfs";
                SetLocalTempFilename(ReviewId, ContactId, "get_pdfs");
                SetRemoteFileNames(ReviewId, ContactId, "get_pdfs/", "dois.tsv");
                DoGetPdfs(ReviewId, ContactId);
                return;
            }
            if (_title.StartsWith("[Apply to OpenAlex Auto Update]"))
            {
                OpenAlexAutoUpdate = true;
            }

            // simply delete a model - no further processing required
            if (_title == "DeleteThisModel~~")
            {
                SetRemoteFileNames(ReviewId, ContactId, "user_models/", "DataForScoring.tsv");
                DeleteModel();
                return;
            }

            if (_title.Contains("¬¬CheckScreening"))
            {
                SetLocalTempFilename(ReviewId, ContactId, "ChckS");
                SetRemoteFileNames(ReviewId, ContactId, "check_screening/", "");
                DoApplyCheckOrPriorityScreening2(ReviewId, ContactId, "ChckS");
                return;
            }
            if (_title.Contains("¬¬PriorityScreening"))
            {
                SetLocalTempFilename(ReviewId, ContactId, "PrioS");
                SetRemoteFileNames(ReviewId, ContactId, "priority_screening_simulation/", "");
                DoApplyCheckOrPriorityScreening2(ReviewId, ContactId, "PrioS");
                return;
            }
            // We're setting attributes, and therefore building or rebuilding a model
            if (_attributeIdOn + _attributeIdNotOn != -2)
            {
                SetLocalTempFilename(ReviewId, ContactId, "Build");
                // setting filenames later once we have a modelid
                DoTrainClassifier(ReviewId, ContactId);
                return;
            }

            // if we're not setting attributes AND classifierId is positive, we're scoring using an existing user model
            if (_attributeIdOn + _attributeIdNotOn == -2 && _classifierId > 0)
            {
                SetLocalTempFilename(ReviewId, ContactId, "Apply");
                // setting remote filenames a bit later for this one, as we don't know yet whether the current reviewid is correct, or if the selected model is from another review
                DoApplyClassifier2(ReviewId, ContactId, "user_models/");
                return;
            }
            // if we're not setting attributes AND classifierId is NEGATIVE, we're scoring using a built-in model
            if (_attributeIdOn + _attributeIdNotOn == -2 && _classifierId < 0)
            {
                SetLocalTempFilename(ReviewId, ContactId, "Apply");
                // setting remote filenames a bit later
                DoApplyClassifier2(ReviewId, ContactId, "builtin_model/");
                return;
            }

        }
        private void DoTrainClassifier(int ReviewId, int ContactId) // building a classifier
        {
            RunType = "TrainClassifier";
            using (SqlConnection connection = new SqlConnection(DataConnection.ConnectionString))
            {
                int NewJobId = 0;
                connection.Open();

                if (_classifierId == -1) // building a new classifier: we save a new model into the database
                {
                    buildingNewModel = true;
                    using (SqlCommand command = new SqlCommand("st_ClassifierSaveModel", connection))//Also checks if some classifier build job is already running
                    {//we do the check and job creation in a single SP as we need the operation to be "all or nothing"
                        command.CommandType = System.Data.CommandType.StoredProcedure;
                        command.Parameters.Add(new SqlParameter("@REVIEW_ID", ReviewId));
                        command.Parameters.Add(new SqlParameter("@MODEL_TITLE", _title + " (in progress...)"));
                        command.Parameters.Add(new SqlParameter("@CONTACT_ID", ContactId));
                        command.Parameters.Add(new SqlParameter("@ML_MODEL_NAME", _mlModelName));
                        command.Parameters.Add(new SqlParameter("@ATTRIBUTE_ID_ON", _attributeIdOn));
                        command.Parameters.Add(new SqlParameter("@ATTRIBUTE_ID_NOT_ON", _attributeIdNotOn));
                        command.Parameters.Add(new SqlParameter("@NEW_MODEL_ID", 0));
                        command.Parameters["@NEW_MODEL_ID"].Direction = System.Data.ParameterDirection.Output;
                        command.Parameters.Add(new SqlParameter("@NewJobId", System.Data.SqlDbType.Int));
                        command.Parameters["@NewJobId"].Direction = System.Data.ParameterDirection.Output;
                        command.ExecuteNonQuery();
                        _classifierId = Convert.ToInt32(command.Parameters["@NEW_MODEL_ID"].Value);
                        if (_classifierId == 0) // i.e. another train session is running / it's not been the specified length of time between running training yet
                        {
                            _returnMessage = "Already running";
                            return;
                        }
                        else
                        {
                            _returnMessage = "Starting...";
                            NewJobId = (int)command.Parameters["@NewJobId"].Value;
                        }
                    }
                }
                else
                {
                    _returnMessage = "";
                    //newModelId = _classifierId; // we're rebuilding an existing classifier - we mark this is starting and check it's not already running
                    NewJobId = CanRunCheckAndMarkAsStarting(ReviewId, ContactId, "Build", ReviewId, (_title.Contains(" (rebuilding...)") ? _title : _title + " (rebuilding...)"));
                    if (NewJobId == 0)
                    {
                        return;
                    }
                }

                // we have a modelid now, so will set the remote filenames
                ModelReviewId = ReviewId; // when building a model, this is always the same as the current review
                SetRemoteFileNames(ReviewId, ContactId, "user_models/", "DataForTraining.tsv");
                if (!QueryDbAndSaveTempFileWithLabels(ReviewId, ContactId, NewJobId)) // there wasn't enough data
                {
                    UndoChangesToClassifierRecord(NewJobId, false);
                    return;
                }

                // now save the temp file with labels for training
                if (_mlModelName == "oldLogReg")
                {

                }
                else
                {
                    // Add here: putting options file / user prompts onto blob

                    //// looks like the latest versions of the new models don't need this after all
                    ////new models require more data to work well-enough - Sam's code will work with 7 per class, but it's way better with almost twice that...
                    //if (!QueryDbAndSaveTempFileWithLabels(ReviewId, ContactId, NewJobId, 13, 13, 30)) // there wasn't enough data
                    //{
                    //    UndoChangesToClassifierRecord(NewJobId, false);
                    //    return;
                    //}
                    ////new models require two files - training data and one to apply the model to
                    //LocalFileName = LocalFileName.Replace("Build.tsv", "Apply4Build.tsv");
                    //if (!QueryDbAndSaveTempFileWithoutLabels(ReviewId, ContactId))
                    //{
                    //    UndoChangesToClassifierRecord(NewJobId, false);
                    //    return;
                    //}
                    //LocalFileName = LocalFileName.Replace("Apply4Build.tsv", "Build.tsv");//set the filename to what it usually is
                }
                Task.Run(() => FireAndForget(ReviewId, NewJobId, ContactId));
            }
        }
        private void UndoChangesToClassifierRecord(int JobId, bool Leave_a_trace = true, bool DeleteLocalFile = true)
        {
            try
            {
                using (SqlConnection connection = new SqlConnection(DataConnection.ConnectionString))
                {
                    connection.Open();
                    if (buildingNewModel) //building a new classifier
                    {
                        if (!Leave_a_trace)//not leaving traces, we'll delete the record of the empty model
                        {
                            using (SqlCommand command = new SqlCommand("st_ClassifierDeleteModel", connection))
                            {
                                command.CommandType = System.Data.CommandType.StoredProcedure;
                                command.Parameters.Add(new SqlParameter("@REVIEW_ID", ModelReviewId));
                                command.Parameters.Add(new SqlParameter("@MODEL_ID", _classifierId));
                                command.ExecuteNonQuery();
                            }
                        }
                        else //leaving a trace, we mark the failed model as failed
                        {
                            using (SqlCommand command = new SqlCommand("st_ClassifierUpdateModelTitle", connection))
                            {
                                command.CommandType = System.Data.CommandType.StoredProcedure;
                                command.Parameters.Add(new SqlParameter("@MODEL_ID", _classifierId));
                                command.Parameters.Add(new SqlParameter("@TITLE", _title + " (failed)"));
                                command.ExecuteNonQuery();
                            }
                        }
                    }
                    else
                    {//update: we were rebuilding it, re-set the model name
                        using (SqlCommand command = new SqlCommand("st_ClassifierUpdateModelTitle", connection))
                        {
                            command.CommandType = System.Data.CommandType.StoredProcedure;
                            command.Parameters.Add(new SqlParameter("@MODEL_ID", _classifierId));
                            if (!Leave_a_trace)//not leaving traces, rename the model to its original name
                            {
                                command.Parameters.Add(new SqlParameter("@TITLE", _title));
                            }
                            else //leaving a trace...
                            {
                                command.Parameters.Add(new SqlParameter("@TITLE", _title + " (model failed to rebuild)"));
                            }
                            command.ExecuteNonQuery();
                        }
                    }
                }
                if (DeleteLocalFile && File.Exists(LocalFileName)) File.Delete(LocalFileName);

            }
            catch (Exception ex)
            {
                DataFactoryHelper.LogExceptionToFile(ex, ModelReviewId, JobId, "ClassifierCommandV2");
            }
        }
        private void DoApplyClassifier2(int ReviewId, int ContactId, string modelFolder)
        {
            RunType = "ApplyClassifier";
            int NewJobId = 0;
            using (SqlConnection connection = new SqlConnection(DataConnection.ConnectionString))
            {
                connection.Open();

                //[SG]: new 27/09/2021: find out the reviewId for this model, as it might be from a different review
                //added bonus, ensures the current user has access to this model, I guess.
                ModelReviewId = -1; //will be used later
                if (_classifierId > 0) //no need to check for the general pre-built models which are less than zero...
                {
                    using (SqlCommand command = new SqlCommand("st_ClassifierContactModels", connection))
                    {
                        command.CommandType = System.Data.CommandType.StoredProcedure;
                        command.Parameters.Add(new SqlParameter("@CONTACT_ID", ContactId));
                        using (Csla.Data.SafeDataReader reader = new Csla.Data.SafeDataReader(command.ExecuteReader()))
                        {
                            while (reader.Read())
                            {
                                int tempModelid = reader.GetInt32("MODEL_ID");
                                if (tempModelid == _classifierId)
                                {
                                    //we found it, we can stop after getting the actual ReviewId where this model was built: we need it for the filename of the model in the blob
                                    ModelReviewId = reader.GetInt32("REVIEW_ID");
                                    break;
                                }
                            }
                        }
                        command.Cancel();
                    }
                    if (ModelReviewId == -1)
                    {
                        _returnMessage = "Error, Model not found";
                        //the query above didn't find the current model, so we can't/should not continue...
                        return;
                    }
                }
                else
                {
                    ModelReviewId = ReviewId;
                }
                //end of 27/09/2021 addition

                NewJobId = CanRunCheckAndMarkAsStarting(ReviewId, ContactId, "Apply", ModelReviewId, "Apply model");
                if (NewJobId == 0)
                {
                    return;
                }
                // setting RemoteFileNames now that we know the right review id for the model
                SetRemoteFileNames(ModelReviewId, ContactId, modelFolder, "DataForScoring.tsv");
                if (!OpenAlexAutoUpdate)
                {
                    if (!QueryDbAndSaveTempFileWithoutLabels(ReviewId, NewJobId))
                    {
                        return;
                    } //if (OpenAlexAutoUpdate), we create/fill the local file inside FireAndForget, as it can take about 5s per 1000 works, so can easily take minutes.
                }

                Task.Run(() => FireAndForget(ReviewId, NewJobId, ContactId));
            }
        }

        private void DoApplyCheckOrPriorityScreening2(int ReviewId, int ContactId, string CheckOrPriority)
        {
            RunType = CheckOrPriority;
            int NewJobId = CanRunCheckAndMarkAsStarting(ReviewId, ContactId, CheckOrPriority, ModelReviewId, _title);
            if (NewJobId == 0)
            {
                return;
            }
            int MinPositiveClass = 7;
            int MinNegativeClass = 10;
            int MinSampleSize = 20;
            if (CheckOrPriority == "PrioS")
            {
                MinPositiveClass = 20;
                MinNegativeClass = 40;
                MinSampleSize = 200;
            }
            if (!QueryDbAndSaveTempFileWithLabels(ReviewId, ContactId, NewJobId, MinPositiveClass, MinNegativeClass, MinSampleSize)) // there wasn't enough data
            {
                File.Delete(LocalFileName);
                return;
            }
            Task.Run(() => FireAndForget(ReviewId, NewJobId, ContactId));
        }

        private int CanRunCheckAndMarkAsStarting(int ReviewId, int ContactId, string JobType, int ReviewIdOfModel, string title)
        {
            int NewJobId = 0;
            using (SqlConnection connection = new SqlConnection(DataConnection.ConnectionString))
            {
                connection.Open();
                using (SqlCommand command2 = new SqlCommand("st_ClassifierCanRunCheckAndMarkAsStarting", connection))
                {//this SP also checks if a Apply (or build) job is running and creates the new job record if not
                    command2.CommandType = System.Data.CommandType.StoredProcedure;

                    command2.Parameters.Add(new SqlParameter("@MODEL_ID", SqlDbType.Int));
                    command2.Parameters["@MODEL_ID"].Value = _classifierId;
                    command2.Parameters.Add(new SqlParameter("@REVIEW_ID", ReviewId));
                    command2.Parameters.Add(new SqlParameter("@REVIEW_ID_OF_MODEL", SqlDbType.Int));
                    command2.Parameters["@REVIEW_ID_OF_MODEL"].Value = ReviewIdOfModel;
                    command2.Parameters.Add(new SqlParameter("@CONTACT_ID", ContactId));
                    command2.Parameters.Add(new SqlParameter("@JobType", JobType)); //"Apply", "Build", "get_pdfs", "ChckS" (for "Check Screening") "PrioS" (for "priority screening simulation)
                    command2.Parameters.Add(new SqlParameter("@TITLE", title));
                    command2.Parameters.Add(new SqlParameter("@NewJobId", 0));
                    command2.Parameters["@NewJobId"].Direction = System.Data.ParameterDirection.Output;
                    command2.ExecuteNonQuery();
                    NewJobId = Convert.ToInt32(command2.Parameters["@NewJobId"].Value);
                    if (NewJobId == 0)
                    {
                        _returnMessage = "Already running";
                    }
                    else
                    {
                        _returnMessage = "Starting...";
                    }
                }
            }
            return NewJobId;
        }
        private void SetLocalTempFilename(int ReviewId, int ContactId, string JobType)
        {
#if (!CSLA_NETCORE)
				LocalFileName = System.Web.HttpRuntime.AppDomainAppPath + @"UserTempUploads\"
                    + "ReviewID" + ReviewId + "ContactId" + ContactId.ToString() + JobType + ".tsv";
#else
            DirectoryInfo tmpDir = System.IO.Directory.CreateDirectory("UserTempUploads");
            LocalFileName = tmpDir.FullName + "\\ReviewID" + ReviewId + "ContactId" + ContactId.ToString() + JobType + ".tsv";
#endif
        }
        private void SetRemoteFileNames(int ReviewId, int ContactId, string rootFolder, string DataFileName)
        {
            BatchGuid = Guid.NewGuid().ToString();
            if (rootFolder == "user_models/")
            {
                RemoteFolder = rootFolder + DataFactoryHelper.NameBase + "ReviewId" + ReviewId.ToString() + "ModelId" + _classifierId + "/";
                string RemoteModelFolder = rootFolder + DataFactoryHelper.NameBase + "ReviewId" + ModelReviewId.ToString() + "ModelId" + _classifierId + "/";
                if (_mlModelName == "oldLogReg") //original system
                {   // scoring a logreg model
                    if (RunType == "ApplyClassifier")
                    {
                        DataFile = RemoteFolder + ContactId.ToString() + "_" + BatchGuid + "/" + DataFileName;
                        VecFile = RemoteModelFolder + "Vectors.pkl";
                        ClfFile = RemoteModelFolder + "Clf.pkl";
                        ScoresFile = RemoteFolder + ContactId.ToString() + "_" + BatchGuid + "/" + "ScoresFile.tsv";
                    }
                    else
                    {   // building a logreg model
                        DataFile = RemoteFolder + DataFileName;
                        VecFile = RemoteModelFolder + "Vectors.pkl";
                        ClfFile = RemoteModelFolder + "Clf.pkl";
                        ScoresFile = RemoteFolder + "ScoresFile.tsv";
                    }
                }
                else // decision model
                {   // scoring a decision model
                    if (RunType == "ApplyClassifier")
                    {
                        PromptsFile = RemoteFolder + "output/prompt.json";
                        DataFile = RemoteFolder + ContactId.ToString() + "_" + BatchGuid + "/" + "input/" + DataFileName;
                        VecFile = "";
                        ClfFile = "";
                        ScoresFile = RemoteFolder + ContactId.ToString() + "_" + BatchGuid + "/output/"; // actually wants a folder not a file, as there are multiple output files. This folder MUST be empty or it complains
                    }
                    else
                    {   // building a decision model
                        if (_prompts != "")
                        {
                            PromptsFile = RemoteFolder + "input/prompts.txt";
                        }
                        DataFile = RemoteFolder + "input/" + DataFileName;
                        VecFile = RemoteModelFolder + "output/Vectors.pkl";
                        ClfFile = RemoteModelFolder + "output/Clf.pkl";
                        ScoresFile = RemoteFolder + "output/ScoresFile.tsv";
                    }
                }
            }
            else if (rootFolder == "priority_screening_simulation/")
            {
                RemoteFolder = rootFolder + DataFactoryHelper.NameBase + "ReviewId" + ReviewId.ToString() + "/";
                DataFile = RemoteFolder + "PriorityScreeningSimulationData_" + BatchGuid + ".tsv";
                ScoresFile = RemoteFolder + _title.Replace("¬¬PriorityScreening¬¬", "") + ".tsv";
            }
            else if (rootFolder == "check_screening/")
            {
                RemoteFolder = rootFolder + DataFactoryHelper.NameBase + "ReviewId" + ReviewId.ToString() + "ContactId" + ContactId.ToString() + "_" + BatchGuid + "/";
                DataFile = RemoteFolder + "ScreeningCheckData.tsv";
                ScoresFile = RemoteFolder + "ScreeningCheckScores.tsv";
            }
            else if (rootFolder == "builtin_model/")
            {
                RemoteFolder = rootFolder + DataFactoryHelper.NameBase + "ReviewId" + ReviewId.ToString() + "ContactId" + ContactId.ToString() + "_" + BatchGuid + "/";
                DataFile = RemoteFolder + DataFileName;
                VecFile = RemoteFolder + "Vectors.pkl";
                ClfFile = RemoteFolder + "Clf.pkl";
                ScoresFile = RemoteFolder + "ScoresFile.tsv";
            }
            else if (rootFolder == "get_pdfs/")
            {
                RemoteFolder = rootFolder + DataFactoryHelper.NameBase + "ReviewId" + ReviewId.ToString() + "ContactId" + ContactId.ToString() + "_" + BatchGuid + "/";
                DataFile = RemoteFolder + DataFileName;
                ScoresFile = RemoteFolder; // this is just a folder, not a file, as the output is a set of PDFs
            }
        }
        private bool QueryDbAndSaveTempFileWithLabels(int ReviewId, int ContactId, int LogId, int MinPositiveClass = 7, int MinNegativeClass = 7, int MinSampleSize = 20)
        {
            List<Int64> ItemIds = new List<Int64>();
            int positiveClassCount = 0;
            int negativeClasscount = 0;
            int sampleSize = 0;
            try
            {
                using (SqlConnection connection = new SqlConnection(DataConnection.ConnectionString))
                {
                    connection.Open();
                    using (SqlCommand command = new SqlCommand("st_ClassifierGetTrainingData", connection))
                    {
                        command.CommandType = System.Data.CommandType.StoredProcedure;
                        command.Parameters.Add(new SqlParameter("@REVIEW_ID", ReviewId));
                        command.Parameters.Add(new SqlParameter("@ATTRIBUTE_ID_ON", _attributeIdOn));
                        command.Parameters.Add(new SqlParameter("@ATTRIBUTE_ID_NOT_ON", _attributeIdNotOn));
                        using (Csla.Data.SafeDataReader reader = new Csla.Data.SafeDataReader(command.ExecuteReader()))
                        {
                            using (System.IO.StreamWriter file = new System.IO.StreamWriter(LocalFileName, false))
                            {
                                file.WriteLine("PaperId\tPaperTitle\tAbstract\tIncl");
                                //file.WriteLine("0\tand\tand\t98");
                                while (reader.Read())
                                {
                                    if (ItemIds.IndexOf(reader.GetInt64("ITEM_ID")) == -1)
                                    {
                                        sampleSize++;
                                        ItemIds.Add(reader.GetInt64("ITEM_ID"));
                                        WriteDataLineInFileToUpload(reader.GetInt64("ITEM_ID").ToString(), CleanText(reader, "title"),
                                            CleanText(reader, "abstract"), CleanText(reader, "LABEL"), file);
                                        if (reader["LABEL"].ToString() == "1")
                                            positiveClassCount++;
                                        else
                                            negativeClasscount++;
                                    }
                                }
                            }
                        }
                    }
                    if (positiveClassCount < MinPositiveClass)
                    {
                        _returnMessage = "Insufficient Data (Positives count is " + positiveClassCount.ToString() + ").\r\nThis task requires at least "
                            + MinPositiveClass.ToString() + " positive items, "
                            + MinNegativeClass.ToString() + " negative items and "
                            + MinSampleSize.ToString() + " total sample size.";
                        DataFactoryHelper.UpdateReviewJobLog(LogId, ReviewId, "Failed", _returnMessage, "ClassifierCommandV2", true, false);
                        return false;
                    }
                    else if (negativeClasscount < MinNegativeClass)
                    {
                        _returnMessage = "Insufficient Data (Negatives count is " + negativeClasscount.ToString() + ").\r\nThis task requires at least "
                            + MinPositiveClass.ToString() + " positive items, "
                            + MinNegativeClass.ToString() + " negative items and "
                            + MinSampleSize.ToString() + " total sample size.";
                        DataFactoryHelper.UpdateReviewJobLog(LogId, ReviewId, "Failed", _returnMessage, "ClassifierCommandV2", true, false);
                        return false;
                    }
                    else if (sampleSize < MinSampleSize)
                    {
                        _returnMessage = "Insufficient Data (Sample size is " + sampleSize.ToString() + ").\r\nThis task requires at least "
                            + MinPositiveClass.ToString() + " positive items, "
                            + MinNegativeClass.ToString() + " negative items and "
                            + MinSampleSize.ToString() + " total sample size.";
                        DataFactoryHelper.UpdateReviewJobLog(LogId, ReviewId, "Failed", _returnMessage, "ClassifierCommandV2", true, false);
                        return false;
                    }
                }
            }
            catch (Exception ex)
            {
                _returnMessage = "Failed to get data to train classifier";
                DataFactoryHelper.UpdateReviewJobLog(LogId, ReviewId, "Failed to get data to train classifier", "", "ClassifierCommandV2", true, false);
                DataFactoryHelper.LogExceptionToFile(ex, ReviewId, LogId, "ClassifierCommandV2");
                return false;
            }
            if (AppIsShuttingDown)
            {
                _returnMessage = "Cancelled after writing temp file";
                DataFactoryHelper.UpdateReviewJobLog(LogId, ReviewId, "Cancelled after writing temp file", "", "ClassifierCommandV2", true, false);
                return false;
            }
            return true;
        }
        private bool QueryDbAndSaveTempFileWithoutLabels(int ReviewId, int LogId)
        {
            List<Int64> ItemIds = new List<Int64>();
            try
            {
                using (SqlConnection connection = new SqlConnection(DataConnection.ConnectionString))
                {
                    connection.Open();
                    using (SqlCommand command = new SqlCommand("st_ClassifierGetClassificationData", connection))// also deletes data from the classification temp table
                    {
                        command.CommandType = System.Data.CommandType.StoredProcedure;
                        command.Parameters.Add(new SqlParameter("@REVIEW_ID", ReviewId));
                        command.Parameters.Add(new SqlParameter("@ATTRIBUTE_ID_CLASSIFY_TO", _attributeIdClassifyTo));
                        command.Parameters.Add(new SqlParameter("@SOURCE_ID", _sourceId));
                        using (Csla.Data.SafeDataReader reader = new Csla.Data.SafeDataReader(command.ExecuteReader()))
                        {
                            using (System.IO.StreamWriter file = new System.IO.StreamWriter(LocalFileName, false))
                            {
                                string LabelSt = "99";
                                if (RunType == "ApplyClassifier" && _mlModelName != "oldLogReg")
                                {
                                    file.WriteLine("PaperId\tPaperTitle\tAbstract");
                                    LabelSt = "";
                                }
                                else
                                {
                                    file.WriteLine("PaperId\tPaperTitle\tAbstract\tIncl");
                                }

                                while (reader.Read())
                                {
                                    if (ItemIds.IndexOf(reader.GetInt64("ITEM_ID")) == -1)
                                    {
                                        ItemIds.Add(reader.GetInt64("ITEM_ID"));
                                        WriteDataLineInFileToUpload(reader.GetInt64("ITEM_ID").ToString(), CleanText(reader, "title"),
                                            CleanText(reader, "abstract"), LabelSt, file);
                                        
                                    }
                                }
                            }
                            command.Cancel();
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                _returnMessage = "Failed to get data to score";
                try { File.Delete(LocalFileName); }
                catch { }
                DataFactoryHelper.UpdateReviewJobLog(LogId, ReviewId, "Failed to get data to score", "", "ClassifierCommandV2", true, false);
                DataFactoryHelper.LogExceptionToFile(ex, ReviewId, LogId, "ClassifierCommandV2");
                return false;
            }
            if (ItemIds.Count < 1)
            {
                _returnMessage = "Failed: no data to score";
                try { File.Delete(LocalFileName); }
                catch { }
                DataFactoryHelper.UpdateReviewJobLog(LogId, ReviewId, "Failed", "No data to score", "ClassifierCommandV2", true, false);
                return false;
            }
            if (AppIsShuttingDown)
            {
                _returnMessage = "Job cancelled: app is restarting";
                try { File.Delete(LocalFileName); }
                catch { }
                DataFactoryHelper.UpdateReviewJobLog(LogId, ReviewId, "Cancelled after writing temp file", "", "ClassifierCommandV2", true, false);
                return false;
            }
            return true;
        }
        private bool QueryDbAndSaveTempFileWithoutLabelsFromItemIds(int ReviewId, int LogId)
        {
            List<Int64> TallyItemIds = new List<Int64>();
            try
            {
                using (SqlConnection connection = new SqlConnection(DataConnection.ConnectionString))
                {
                    connection.Open();
                    using (SqlCommand command = new SqlCommand("st_ErItemListFromIDs", connection))// also deletes data from the classification temp table
                    {
                        command.CommandType = System.Data.CommandType.StoredProcedure;
                        command.Parameters.Add(new SqlParameter("@RevId", ReviewId));
                        command.Parameters.Add(new SqlParameter("@Items", ItemIds));
                        using (Csla.Data.SafeDataReader reader = new Csla.Data.SafeDataReader(command.ExecuteReader()))
                        {
                            using (System.IO.StreamWriter file = new System.IO.StreamWriter(LocalFileName, false))
                            {
                                //file.WriteLine("PaperId\tPaperTitle\tAbstract\tIncl");
                                //string LabelSt = "99";

                                while (reader.Read())
                                {
                                    Int64 currentItemId = reader.GetInt64("ITEM_ID");
                                    if (TallyItemIds.IndexOf(currentItemId) == -1)
                                    {
                                        TallyItemIds.Add(currentItemId);
                                        WriteDOILineInFileToUpload(reader.GetString("DOI").ToString(), currentItemId, file);
                                    }
                                }
                            }
                            command.Cancel();
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                _returnMessage = "Failed to get data to score";
                try { File.Delete(LocalFileName); }
                catch { }
                DataFactoryHelper.UpdateReviewJobLog(LogId, ReviewId, "Failed to get data to score", "", "ClassifierCommandV2", true, false);
                DataFactoryHelper.LogExceptionToFile(ex, ReviewId, LogId, "ClassifierCommandV2");
                return false;
            }
            if (TallyItemIds.Count < 1)
            {
                _returnMessage = "Failed: no data to score";
                try { File.Delete(LocalFileName); }
                catch { }
                DataFactoryHelper.UpdateReviewJobLog(LogId, ReviewId, "Failed", "No data to score", "ClassifierCommandV2", true, false);
                return false;
            }
            itemIdsForPdfFetching = string.Join(",", TallyItemIds);
            if (AppIsShuttingDown)
            {
                _returnMessage = "Job cancelled: app is restarting";
                try { File.Delete(LocalFileName); }
                catch { }
                DataFactoryHelper.UpdateReviewJobLog(LogId, ReviewId, "Cancelled after writing temp file", "", "ClassifierCommandV2", true, false);
                return false;
            }
            return true;
        }

        private bool QueryDbAndSaveOpenAlexTempFileWithoutLabels(int ReviewId, int ContactId, int LogId)
        {
            List<Int64> Ids = new List<long>();
            try
            {
                using (SqlConnection connection = new SqlConnection(DataConnection.ConnectionString))
                {
                    connection.Open();
                    using (SqlCommand command = new SqlCommand("st_MagAutoUpdateRunResults", connection))
                    {
                        command.CommandType = System.Data.CommandType.StoredProcedure;
                        command.Parameters.Add(new SqlParameter("@MagAutoUpdateRunId", _sourceId));
                        command.Parameters.Add(new SqlParameter("@OrderBy", "AutoUpdate"));
                        command.Parameters.Add(new SqlParameter("@AutoUpdateScore", Convert.ToDouble(0.0)));
                        command.Parameters.Add(new SqlParameter("@StudyTypeClassifierScore", Convert.ToDouble(0.0)));
                        command.Parameters.Add(new SqlParameter("@UserClassifierScore", Convert.ToDouble(0.0)));
                        //command.Parameters.Add(new SqlParameter("@TopN", _TopN)); // edited SQL file to give this a default
                        using (Csla.Data.SafeDataReader reader = new Csla.Data.SafeDataReader(command.ExecuteReader()))
                        {
                            while (reader.Read())
                            {
                                Ids.Add(reader.GetInt64("PaperId"));
                            }
                        }
                    }
                    connection.Close();
                }
            }
            catch (Exception ex)
            {
                DataFactoryHelper.UpdateReviewJobLog(LogId, ReviewId, "Failed", "Failed to get data to score", "ClassifierCommandV2", true, false);
                DataFactoryHelper.LogExceptionToFile(ex, ReviewId, LogId, "ClassifierCommandV2");
                return false;
            }

            if (Ids.Count == 0)
            {
                DataFactoryHelper.UpdateReviewJobLog(LogId, ReviewId, "Failed", "No papers to score", "ClassifierCommandV2", true, false);
                return false;
            }
            if (AppIsShuttingDown)
            {
                string resumeInfoString = Newtonsoft.Json.JsonConvert.SerializeObject(MakeResumeInfo(), Newtonsoft.Json.Formatting.None);
                DataFactoryHelper.UpdateReviewJobLog(LogId, ReviewId, "Cancelled before data-fetch", "", "ClassifierCommandV2", true, false, resumeInfoString);
                return false;
            }
            try
            {
                using (System.IO.StreamWriter file = new System.IO.StreamWriter(LocalFileName, false))
                {
                    //file.WriteLine("\"ITEM_ID\",\"LABEL\",\"TITLE\",\"ABSTRACT\",\"KEYWORDS\",\"REVIEW_ID\"");
                    string LabelSt = "99";
                    if (RunType == "ApplyClassifier" && _mlModelName != "oldLogReg" && _classifierId > 0)
                    {
                        file.WriteLine("PaperId\tPaperTitle\tAbstract");
                        LabelSt = "";
                    }
                    else
                    {
                        file.WriteLine("PaperId\tPaperTitle\tAbstract\tIncl");
                    }
                    int count = 0;
                    int batchSize = 100;//max number of terms in a query is 100. Max page size is 200, but we're restricted by max N of Ids we can ask for
                    bool isFirstPaper = true;
                    while (count < Ids.Count)
                    {
                        string query = "";
                        for (int i = count; i < Ids.Count && i < count + batchSize; i++)
                        {
                            if (query == "")
                            {
                                query = "W" + Ids[i].ToString();
                            }
                            else
                            {
                                query += "|W" + Ids[i].ToString();
                            }
                        }
                        MagMakesHelpers.OaPaperFilterResult resp = MagMakesHelpers.EvaluateOaPaperFilter("openalex_id:https://openalex.org/" + query, batchSize.ToString(), "1", false);
                        //"resp" can be null, if the communication failed, would trigger an exception logged via the catch
                        foreach (MagMakesHelpers.OaPaper pm in resp.results)
                        {
                            

                            if (isFirstPaper)
                            {
                                isFirstPaper = false;
                                if (pm.title == "" && (pm.abstract_inverted_index == null || pm.abstract_inverted_index.Count == 0))
                                {//we spoof the first paper if and only if both title and abstract are empty, otherwise the file can't be parsed by the ML side 
                                    file.WriteLine(pm.id.Replace("https://openalex.org/W", "") + "\t" +
                                            "and" + "\t" + //"and" is a stopword, so equivalent to the empty field
                                            "and" + LabelSt == "" ? "" : "\t" +
                                            "99");
                                    continue;
                                }
                            }
                            WriteDataLineInFileToUpload(pm.id.Replace("https://openalex.org/W", "")
                                , MagMakesHelpers.CleanText(pm.title)
                                , MagMakesHelpers.CleanText(MagMakesHelpers.ReconstructInvertedAbstract(pm.abstract_inverted_index))
                                , LabelSt == "" ? "" : "99", file);

                            //file.WriteLine(pm.id.Replace("https://openalex.org/W", "") + "\t" +
                            //                MagMakesHelpers.CleanText(pm.title) + "\t" +
                            //                MagMakesHelpers.CleanText(MagMakesHelpers.ReconstructInvertedAbstract(pm.abstract_inverted_index)) + "\t" +
                            //                "99");
                        }
                        count += batchSize;
                        if (AppIsShuttingDown)
                        {
                            file.Close();
                            break;//can't delete the file inside the "using file" block!
                        }
                    }
                }
                if (AppIsShuttingDown)
                {//now we can delete the file!
                    try { File.Delete(LocalFileName); } catch { }
                    string resumeInfoString = Newtonsoft.Json.JsonConvert.SerializeObject(MakeResumeInfo(), Newtonsoft.Json.Formatting.None);
                    DataFactoryHelper.UpdateReviewJobLog(LogId, ReviewId, "Cancelled during data-fetch", "", "ClassifierCommandV2", true, false, resumeInfoString);
                    return false;
                }
            }
            catch (Exception ex)
            {
                try { File.Delete(LocalFileName); }
                catch { }//empty catch, not worth the effort!
                DataFactoryHelper.UpdateReviewJobLog(LogId, ReviewId, "Failed", "Failed at fetching data from OA", "ClassifierCommandV2", true, false);
                DataFactoryHelper.LogExceptionToFile(ex, ReviewId, LogId, "ClassifierCommandV2");
                return false;
            }
            return true;
        }

        // ************************* Now the async stuff starts. All types of calls end above with a call to FireAndForget, which then controls program flow from here on ******************
        // ************************* Exceptions need to be caught within local code as there is nothing else than can catch them now, and if not caught, can bring ER down ******************
        private async void FireAndForget(int ReviewId, int LogId, int ContactId)
        {
            if (RunType == "ApplyClassifier" && OpenAlexAutoUpdate)
            {//getting data from OpenAlex, which is slow, so we do it here, rather than when the user is still waiting for the ER API to answer.
                if (!QueryDbAndSaveOpenAlexTempFileWithoutLabels(ReviewId, ContactId, LogId))
                {
                    return;
                }
            }

            // everything uploads a temp file to blob. Also uploads the prompts file when present
            if (!UploadTempFileOrFilesToBlob(ReviewId, LogId))
            {
                if (RunType == "TrainClassifier")
                {
                    bool DeleteLocalFile = !AppIsShuttingDown;
                    UndoChangesToClassifierRecord(LogId, true, DeleteLocalFile);
                }
                return;
            }
            // looks like the latest version of Sam's new model doesn't need this after all
            //but for new classifier system, we upload also a file to apply the new model to
            //if (RunType == "TrainClassifier" && _mlModelName != "oldLogReg")
            //{ ///ALERT: this may need SIGNIFICANT revising to make resuming of (new) build jobs work!!
            //    LocalFileName = LocalFileName.Replace("Build.tsv", "Apply4Build.tsv");
            //    DataFile = DataFile.Replace("DataForTraining.tsv", "DataForTrainingEvaluation.tsv");
            //    if (!UploadTempFileToBlob(ReviewId, LogId))
            //    {
            //        bool DeleteLocalFile = !AppIsShuttingDown;
            //        UndoChangesToClassifierRecord(LogId, true, DeleteLocalFile);
            //        return;
            //    }
            //    LocalFileName = LocalFileName.Replace("Apply4Build.tsv", "Build.tsv");//set the filenames back to what it usually is
            //    DataFile = DataFile.Replace("DataForTrainingEvaluation.tsv", "DataForTraining.tsv");
            //}
            Dictionary<string, object> parameters = GetAdfParameters(RunType);

            if (parameters.Count == 0 && RunType == "TrainClassifier")
            {
                UndoChangesToClassifierRecord(LogId, true);
                return;
            }

            // everything triggers the ADF API
            bool DFresult = await RunDataFactoryJobAsync(ReviewId, LogId, parameters);
            if (DFresult) //if DF didn't work, we trust the reason was logged appropriately either in DFHelper or in RunDataFactoryJobAsync
            {
                AfterDataFactory(ReviewId, LogId, ContactId);
            }
            else //DF did not work
            {
                if (RunType == "TrainClassifier")
                {
                    UndoChangesToClassifierRecord(LogId, true);
                }
            }
        }
        private void AfterDataFactory(int ReviewId, int LogId, int ContactId)
        {
            switch (RunType)// ADF has completed, so we now process results
            {
                case "TrainClassifier":
                    //IMPORTANT! We do NOT delete training data as having it allows to rebuild models at ANY time, and it did save the day already once in the past
                    DownloadTrainClassifierResults(ReviewId, LogId);
                    break;
                case "ApplyClassifier":
                    DownloadApplyClassifierResults(LogId, ContactId, ReviewId);//will "cleanup" data uploaded
                    break;
                case "PrioS":
                    // We literally do fire and forget here, as we don't need to do anything with the results
                    //we do delete the uploaded file, though
                    try
                    {
                        BlobOperations.DeleteIfExists(blobConnection, "eppi-reviewer-data", DataFile);
                    }
                    catch (Exception ex)
                    {
                        DataFactoryHelper.UpdateReviewJobLog(LogId, ReviewId, "Failed to delete uploaded file", "", "ClassifierCommandV2", true, false);
                        DataFactoryHelper.LogExceptionToFile(ex, ReviewId, LogId, "ClassifierCommandV2");
                        break;
                    }
                    DataFactoryHelper.UpdateReviewJobLog(LogId, ReviewId, "Ended", "", "ClassifierCommandV2", true, true);
                    break;
                case "ChckS":
                    DownloadApplyClassifierResults(LogId, ContactId, ReviewId);//will "cleanup" data uploaded                        
                    break;
                case "get_pdfs":
                    DownloadPdfFiles(LogId, ContactId, ReviewId);
                    break;
                default: // should never hit this
                    break;
            }
        }
        private bool UploadTempFileOrFilesToBlob(int ReviewId, int LogId)
        {
            if (AppIsShuttingDown)
            {
                string resumeInfoString = Newtonsoft.Json.JsonConvert.SerializeObject(MakeResumeInfo(), Newtonsoft.Json.Formatting.None);
                DataFactoryHelper.UpdateReviewJobLog(LogId, ReviewId, "Cancelled before upload", "", "ClassifierCommandV2", true, false, resumeInfoString);
                return false;
            }
            try
            {
                DataFactoryHelper.UpdateReviewJobLog(LogId, ReviewId, "Uploading", "", "ClassifierCommandV2");
                using (var fileStream = System.IO.File.OpenRead(LocalFileName))
                {
                    BlobOperations.UploadStream(blobConnection, "eppi-reviewer-data", DataFile, fileStream);
                }
                // this is just for the decision model
                if (PromptsFile != "" && _prompts != "")
                {
                    DataFactoryHelper.UpdateReviewJobLog(LogId, ReviewId, "Uploading", "", "ClassifierCommandV2");
                    BlobOperations.UploadString(blobConnection, "eppi-reviewer-data", PromptsFile, _prompts);
                }
            }
            catch (Exception ex)
            {
                DataFactoryHelper.LogExceptionToFile(ex, ReviewId, LogId, "ClassifierCommandV2");
                if (File.Exists(LocalFileName))
                {
                    try
                    {
                        File.Delete(LocalFileName);
                    }
                    catch { }
                }
                BlobOperations.DeleteIfExists(blobConnection, "eppi-reviewer-data", DataFile);
                DataFactoryHelper.UpdateReviewJobLog(LogId, ReviewId, "Failed to upload data", "", "ClassifierCommandV2", true, false);
                return false;
            }
            if (AppIsShuttingDown)
            {
                string resumeInfoString = Newtonsoft.Json.JsonConvert.SerializeObject(MakeResumeInfo(), Newtonsoft.Json.Formatting.None);
                DataFactoryHelper.UpdateReviewJobLog(LogId, ReviewId, "Cancelled after upload", "", "TrainingRunCommandV2", true, false, resumeInfoString);
                return false;
            }
            try
            {
                File.Delete(LocalFileName);
            }
            catch { }
            return true;
        }

        private Dictionary<string, object> GetAdfParameters(string jobType)
        {
            if (jobType == "TrainClassifier" && _mlModelName != "oldLogReg")
            {//completely different parameters are used for the newer classifiers (25/07/2025)
                //string modelName = "N/A";
                //var mdl = ClassifierContactModel.MlModels[_mlModelName];
                //if (mdl == null)
                //{//something is wrong, we're trying to train for a model we did not recognise
                //    //code calling this method will detect the case where we return no params at all
                //    return new Dictionary<string, object>();
                //}
                //else
                //{
                //    modelName = mdl;
                //}
                Dictionary<string, object> parameters = new Dictionary<string, object>
                {
                     { "csv_path", DataFile }
                    ,{ "prompt_path", PromptsFile }
                    ,{ "working_container_url", AzureSettings.productionBlobContainer }
                    ,{ "output_container_path", RemoteFolder + "output/" }
                    ,{ "title_header", "PaperTitle"  }
                    ,{ "abstract_header", "Abstract" }
                    ,{ "label_header", "Incl" }
                    ,{ "positive_class_value", 1 }
                };
                return parameters;
            }
            else if (jobType == "get_pdfs")
            {
                var uri = new Uri(AzureSettings.productionBlobContainer);
                string containerName = uri.AbsolutePath.Trim('/');
                Dictionary<string, object> parameters = new Dictionary<string, object>
                {
                    {"inputUri", "azureml://datastores/" + "eppi_reviewer_data" + "/paths/" + DataFile },
                    {"outputUri", "azureml://datastores/" + "eppi_reviewer_data" + "/paths/" + ScoresFile }, // a folder not a file
                    {"useScopus", false }
                };
                return parameters;
            }
            else if (jobType == "ApplyClassifier" && _mlModelName != "oldLogReg" && _classifierId > 0) // H2O decision model
            {
                Dictionary<string, object> parameters = new Dictionary<string, object>
                {
                     { "csv_path", DataFile }
                    ,{ "prompt_path", PromptsFile }
                    ,{ "working_container_url", AzureSettings.productionBlobContainer }
                    ,{ "output_container_path", ScoresFile } // this is actually a folder, not a file
                    ,{ "title_header", "PaperTitle"  }
                    ,{ "abstract_header", "Abstract" }
                    ,{ "label_header", "Incl" }
                    ,{ "positive_class_value", 1 }
                };
                return parameters;
            }
            else
            {
                Dictionary<string, object> parameters = new Dictionary<string, object> // most classifiers
                {
                    {"DataFile", DataFile },
                    {"ScoresFile", ScoresFile },
                    {"EPPIReviewerApiRunId", BatchGuid},
                    {"VecFile", VecFile},
                    {"ClfFile", ClfFile}
                };
                switch (jobType)
                {
                    case "TrainClassifier":
                        parameters.Add("do_build_log_reg", true);
                        break;
                    case "ApplyClassifier":
                        parameters.Add(GetModelParam(), true);
                        break;
                    case "PrioS":
                        parameters.Add("do_priority_screening_simulation", true);
                        break;
                    case "ChckS":
                        parameters.Add("do_check_screening", true);
                        break;
                    case "get_pdfs":
                        parameters.Add("do_get_pdfs", true);
                        break;
                }
                return parameters;
            }
        }

        private string GetModelParam()
        {
            switch (_classifierId)
            {
                case -1:
                    return "do_original_rct_classifier_b";
                case -2:
                    return "do_systematic_reviews_classifier_b";
                case -3:
                    return "do_economic_eval_classifier_b";
                case -4:
                    return "do_cochrane_rct_classifier_b";
                case -5:
                    return "do_covid_map_categories_b";
                case -6:
                    return "do_long_covid_svm_b";
                case -7:
                    return "do_progress_plus"; // this one isn't deployed on ER6
                case -8:
                    return "do_pubmed_study_designs_b"; // this one is in ER4 only for admins, but it's not very good, so I didn't deploy to ER6
                case -9:
                    return "do_pubmed_study_designs_b";

                default: return _mlModelName == "oldLogReg" ? "do_score_log_reg" : "do_score_h20"; // i.e. a user custom model
            }
        }

        private async Task<bool> RunDataFactoryJobAsync(int ReviewId, int LogId, Dictionary<string, object> parameters)
        {
            bool DataFactoryRes = false;
            try
            {
                DataFactoryHelper DFH = new DataFactoryHelper();
                AddResumeInfoToDFH(DFH);
                string pipelineName = "EPPI-Reviewer_API";
                if (RunType == "TrainClassifier" && _mlModelName != "oldLogReg")
                {
                    pipelineName = "Sam decision model screening learning";
                }
                else if (RunType == "ApplyClassifier" && _mlModelName == "H2O-4B-FT")
                {
                    pipelineName = "Sam decision model screening inference";
                }

                if (RunType == "get_pdfs")
                {
                    pipelineName = "fetch-everything-rest";

                }
                DFH.resumeInfo.Add(new KeyValuePair<string, object>("pipelineName", pipelineName));
                DataFactoryRes = await DFH.RunDataFactoryProcessV2(pipelineName, parameters, ReviewId, LogId, "ClassifierCommandV2", this.CancelToken);
            }
            catch (Exception ex)
            {
                DataFactoryHelper.LogExceptionToFile(ex, ReviewId, LogId, "ClassifierCommandV2");
                DataFactoryHelper.UpdateReviewJobLog(LogId, ReviewId, "Failed at DataFactory", "", "ClassifierCommandV2", true, false);
                return false;
            }
            if (DataFactoryRes)
            {
                if (AppIsShuttingDown)//DF will log if ER signalled to shut down while DF is running, so here we're only checking if the shut down signal happened After DF last checked
                {
                    string resumeInfoString = Newtonsoft.Json.JsonConvert.SerializeObject(MakeResumeInfo(), Newtonsoft.Json.Formatting.None);
                    DataFactoryHelper.UpdateReviewJobLog(LogId, ReviewId, "Cancelled after DF", "", "ClassifierCommandV2", true, false, resumeInfoString);
                    return false;
                }
                return true;
            }
            else
            {
                return false;
            }
        }
        private bool DownloadTrainClassifierResults(int ReviewId, int LogId)
        {
            try
            {
                double accuracy = 0;
                double precision = 0;
                double recall = 0;
                double auc = 0;
                bool usedPrompts = false;
                string modelPerformance = "";

                if (_mlModelName == "oldLogReg")
                {
                    MemoryStream ms = BlobOperations.DownloadBlobAsMemoryStream(blobConnection, "eppi-reviewer-data", RemoteFolder + "stats.tsv");
                    using (StreamReader tsvReader = new StreamReader(ms))
                    {
                        string line = tsvReader.ReadLine();//headers line!!
                        line = tsvReader.ReadLine();//data line!!
                        if (line != null)
                        {
                            string[] data = line.Split('\t');
                            accuracy = GetSafeValue(data[0]);
                            precision = GetSafeValue(data[1]);
                            recall = GetSafeValue(data[2]);
                            auc = GetSafeValue(data[3]);
                        }
                    }
                }
                else
                {
                    if (PromptsFile != "")
                    {
                        usedPrompts = true;
                    }
                    MemoryStream ms = BlobOperations.DownloadBlobAsMemoryStream(blobConnection, "eppi-reviewer-data", RemoteFolder + "output/select-threshold.html");
                    using (StreamReader stringReader = new StreamReader(ms))
                    {
                        modelPerformance = stringReader.ReadToEnd();
                    }
                    MemoryStream ms2 = BlobOperations.DownloadBlobAsMemoryStream(blobConnection, "eppi-reviewer-data", RemoteFolder + "output/metrics.json");
                    using (StreamReader stringreader = new StreamReader(ms2))
                    {
                        string mj = stringreader.ReadToEnd();
                        if (mj != null && mj != "")
                        {
                            metricsJson result = JsonConvert.DeserializeObject<metricsJson>(mj);
                            precision = result.evaluation.seed.average_precision;
                            auc = result.evaluation.seed.roc_auc;
                        }
                    }
                }
                using (SqlConnection connection = new SqlConnection(DataConnection.ConnectionString))
                {
                    connection.Open();
                    using (SqlCommand command2 = new SqlCommand("st_ClassifierUpdateModel", connection))
                    {
                        command2.CommandType = System.Data.CommandType.StoredProcedure;

                        command2.Parameters.Add(new SqlParameter("@MODEL_ID", _classifierId));
                        command2.Parameters.Add(new SqlParameter("@TITLE", _title));
                        command2.Parameters.AddWithValue("@ACCURACY", accuracy);
                        command2.Parameters.AddWithValue("@AUC", auc);
                        command2.Parameters.AddWithValue("@PRECISION", precision);
                        command2.Parameters.AddWithValue("@RECALL", recall);
                        command2.Parameters.AddWithValue("@USED_PROMPTS", usedPrompts);
                        command2.Parameters.AddWithValue("@MODEL_PERFORMANCE", modelPerformance);
                        command2.Parameters.Add(new SqlParameter("@CHECK_MODEL_ID_EXISTS", 0));
                        command2.Parameters["@CHECK_MODEL_ID_EXISTS"].Direction = System.Data.ParameterDirection.Output;
                        command2.ExecuteNonQuery();
                        //if (Convert.ToInt32(command2.Parameters["@CHECK_MODEL_ID_EXISTS"].Value) == 0)
                        //{
                        //	DeleteModelAsync();
                        //}
                    }
                    connection.Close();
                }
                //IMPORTANT! We do NOT delete training data as having it allows to rebuild models at ANY time, and it did save the day already once in the past
                DataFactoryHelper.UpdateReviewJobLog(LogId, ReviewId, "Ended", "", "ClassifierCommandV2", true, true);
            }
            catch (Exception ex)
            {
                UndoChangesToClassifierRecord(LogId, true);
                DataFactoryHelper.LogExceptionToFile(ex, ReviewId, LogId, "ClassifierCommandV2");
                DataFactoryHelper.UpdateReviewJobLog(LogId, ReviewId, "Failed to download data", "", "ClassifierCommandV2", true, false);
                return false;
            }
            return true;
        }

        private bool DownloadApplyClassifierResults(int LogId, int ContactId, int ReviewId)
        {
            DataTable Scores = new DataTable();
            try
            {
                Scores = LoadResultsIntoDatatable(ReviewId);
                if (AppIsShuttingDown)//Last "graceful shutdown" chance
                {
                    string resumeInfoString = Newtonsoft.Json.JsonConvert.SerializeObject(MakeResumeInfo(), Newtonsoft.Json.Formatting.None);
                    DataFactoryHelper.UpdateReviewJobLog(LogId, ReviewId, "Cancelled after Downloading results", "", "ClassifierCommandV2", true, false, resumeInfoString);
                    return false;
                }
                // some classifiers just return a single value; others return multiple ones, with each category in 'PredictedLabel'
                // datatables with the 'predictedlabel' field have 4 columns
                if (Scores.Columns.Count > 3)
                {
                    // get a list of the unique values
                    var uniqueValues = Scores.AsEnumerable()
                                .Select(row => row.Field<string>("PredictedLabel"))
                                .Distinct();

                    // go through each value and create a search + results set for each
                    foreach (var value in uniqueValues)
                    {
                        DataTable subset = Scores.AsEnumerable()
                                                .Where(row => row.Field<string>("PredictedLabel") == value)
                                                .CopyToDataTable();
                        subset.Columns.Remove("PredictedLabel");
                        LoadDataTableIntoDatabase(subset, ContactId, value.ToString(), LogId, ReviewId);
                    }
                }
                else
                {
                    LoadDataTableIntoDatabase(Scores, ContactId, _title, LogId, ReviewId);
                }

                DataFactoryHelper.UpdateReviewJobLog(LogId, ReviewId, "Ended", "", "ClassifierCommandV2", true, true);
            }
            catch (Exception ex)
            {
                DataFactoryHelper.UpdateReviewJobLog(LogId, ReviewId, "Failed at downloading/saving results", "", "ClassifierCommandV2", true, false);
                DataFactoryHelper.LogExceptionToFile(ex, ReviewId, LogId, "ClassifierCommandV2");
                return false;
            }

            try
            {
                if (RunType == "ApplyClassifier" && _mlModelName != "oldLogReg")
                {
                    string folderPrefix = ScoresFile.Replace("output/", "");
                    var blobs = BlobOperations.Blobfilenames(
                        blobConnection, "eppi-reviewer-data", folderPrefix);

                    // JT added this in case of catastrophic error somewhere that means that folderPrefix is empty, meaning we'd
                    // delete every file in the storage area. That would be bad.
                    if (blobs.Count > 50 || folderPrefix.Length < 17)
                    {
                        throw new Exception("Too many blobs or folder prefix too short, not deleting remote files for safety");
                    }

                    foreach (var blob in blobs.Where(b => b.IsFile))
                    {
                        BlobOperations.DeleteIfExists(blobConnection, "eppi-reviewer-data", blob.BlobName);
                    }
                }
                else
                {
                    BlobOperations.DeleteIfExists(blobConnection, "eppi-reviewer-data", DataFile);
                    BlobOperations.DeleteIfExists(blobConnection, "eppi-reviewer-data", ScoresFile);
                }
            }
            catch (Exception ex)
            {
                DataFactoryHelper.UpdateReviewJobLog(LogId, ReviewId, "Failed deleting remote files", "", "ClassifierCommandV2", true, false);
                DataFactoryHelper.LogExceptionToFile(ex, ReviewId, LogId, "ClassifierCommandV2");
            }
            return true;
        }
        private DataTable LoadResultsIntoDatatable(int ReviewId)
        {
            MemoryStream ms;
            if (RunType == "ApplyClassifier" && _mlModelName != "oldLogReg" && _classifierId > 0)
            {
                ms = BlobOperations.DownloadBlobAsMemoryStream(blobConnection, "eppi-reviewer-data", ScoresFile + "predictions.csv");
            }
            else
            {
                ms = BlobOperations.DownloadBlobAsMemoryStream(blobConnection, "eppi-reviewer-data", ScoresFile);
            }

            DataTable dt = new DataTable("Scores");
            int indexScore = -1;
            int IndexItemId = -1;
            int IndexPredictedLabel = -1;

            using (StreamReader tsvReader = new StreamReader(ms))
            {
                string line = tsvReader.ReadLine();//headers line
                char splitChar = line.IndexOf(',') > 0 ? ',' : '\t';
                string[] lines = line.Split(splitChar);
                // we do this because we want to make sure we have the right indexes for each column (used next) and they can vary depending on classifier
                for (int i = 0; i < lines.Length; i++)
                {
                    if (lines[i] == "SCORE" || lines[i] == "Score" || lines[i] == "probabilities" || lines[i] == "screening_score")
                    {
                        indexScore = i;
                    }
                    if (lines[i] == "ITEM_ID" || lines[i] == "PaperId")
                    {
                        IndexItemId = i;
                    }
                    if (lines[i] == "PredictedLabel")
                    {
                        IndexPredictedLabel = i;
                    }
                }
                dt.Columns.Add("SCORE", System.Type.GetType("System.Decimal"));
                dt.Columns.Add("ITEM_ID");
                dt.Columns.Add(!OpenAlexAutoUpdate ? "REVIEW_ID" : "MAG_AUTO_UPDATE_RUN_ID");
                if (IndexPredictedLabel != -1)
                {
                    dt.Columns.Add("PredictedLabel");
                }

                while ((line = tsvReader.ReadLine()) != null)
                {
                    string[] data = line.Split(splitChar);
                    if (IndexPredictedLabel == -1)
                    {
                        if (data[IndexItemId].Length > 2) // protection against any empty rows
                        {
                            dt.Rows.Add(GetSafeValue(data[indexScore]), long.Parse(data[IndexItemId]), !OpenAlexAutoUpdate ? ReviewId : _sourceId);
                        }
                    }
                    else
                    {
                        if (data[IndexItemId].Length > 2)
                        {
                            dt.Rows.Add(GetSafeValue(data[indexScore]), long.Parse(data[IndexItemId]), !OpenAlexAutoUpdate ? ReviewId : _sourceId, data[IndexPredictedLabel]); // (OpenAlexUpdates have no PredictedLabel column)
                        }
                    }
                }
            }
            return dt;
        }
        private void LoadDataTableIntoDatabase(DataTable dt, int ContactId, string title, int LogId, int ReviewId)
        {
            if (OpenAlexAutoUpdate)
            {
                LoadDataTableIntoOpenAlexAutoUpdate(dt, ContactId, title, LogId, ReviewId);
                return;
            }
            using (SqlConnection connection = new SqlConnection(DataConnection.ConnectionString))
            {
                connection.Open();
                using (SqlBulkCopy sbc = new SqlBulkCopy(connection))
                {
                    sbc.DestinationTableName = "TB_CLASSIFIER_ITEM_TEMP";
                    sbc.ColumnMappings.Clear();
                    sbc.ColumnMappings.Add("SCORE", "SCORE");
                    sbc.ColumnMappings.Add("ITEM_ID", "ITEM_ID");
                    sbc.ColumnMappings.Add("REVIEW_ID", "REVIEW_ID");
                    sbc.BatchSize = 1000;
                    sbc.WriteToServer(dt);
                }
                string SearchTitle = title;
                if (_title.Contains("¬¬CheckScreening"))
                {
                    SearchTitle = "Screening check results ordered with those mostly likely relevant at the top";
                }
                // Create a new search to 'hold' the results
                //int searchId = 0;
                using (SqlCommand command = new SqlCommand("st_ClassifierCreateSearchList", connection))
                {
                    command.CommandType = System.Data.CommandType.StoredProcedure;
                    command.CommandTimeout = 300;
                    command.Parameters.Add(new SqlParameter("@REVIEW_ID", ReviewId));
                    command.Parameters.Add(new SqlParameter("@CONTACT_ID", ContactId));
                    command.Parameters.Add(new SqlParameter("@SEARCH_TITLE", SearchTitle));
                    command.Parameters.Add(new SqlParameter("@HITS_NO", dt.Rows.Count));
                    command.Parameters.Add(new SqlParameter("@NEW_SEARCH_ID", 0));
                    command.Parameters["@NEW_SEARCH_ID"].Direction = System.Data.ParameterDirection.Output;
                    command.ExecuteNonQuery();
                    //searchId = Convert.ToInt32(command.Parameters["@NEW_SEARCH_ID"].Value); not sure we need this any more
                }
            }
        }

        private void LoadDataTableIntoOpenAlexAutoUpdate(DataTable dt, int ContactId, string title, int LogId, int ReviewId)
        {
            string field = "UserClassifierScore";
            string StudyTypeClassifier = "";
            if (_classifierId < 0)
            {
                field = "StudyTypeClassifierScore";
            }
            if (_classifierId < 0)
            {
                switch (_classifierId)
                {
                    case -1:
                        StudyTypeClassifier = "RCT";
                        break;
                    case -2:
                        StudyTypeClassifier = "Systematic review";
                        break;
                    case -3:
                        StudyTypeClassifier = "Economic evaluation";
                        break;
                    case -4:
                        StudyTypeClassifier = "Cochrane RCT";
                        break;
                }
            }
            try
            {
                using (SqlConnection connection = new SqlConnection(DataConnection.ConnectionString))
                {
                    connection.Open();
                    using (SqlBulkCopy sbc = new SqlBulkCopy(connection))
                    {
                        sbc.DestinationTableName = "TB_MAG_AUTO_UPDATE_CLASSIFIER_TEMP";
                        sbc.ColumnMappings.Clear();
                        sbc.ColumnMappings.Add("SCORE", "Score");
                        sbc.ColumnMappings.Add("ITEM_ID", "PaperId");
                        sbc.ColumnMappings.Add("MAG_AUTO_UPDATE_RUN_ID", "MAG_AUTO_UPDATE_RUN_ID");
                        sbc.BatchSize = 1000;
                        sbc.WriteToServer(dt);
                    }

                    using (SqlCommand command = new SqlCommand("st_MagAutoUpdateClassifierScoresUpdate", connection))
                    {
                        command.CommandType = System.Data.CommandType.StoredProcedure;
                        command.Parameters.Add(new SqlParameter("@MAG_AUTO_UPDATE_RUN_ID", _sourceId));
                        command.Parameters.Add(new SqlParameter("@Field", field));
                        command.Parameters.Add(new SqlParameter("@StudyTypeClassifier", StudyTypeClassifier));
                        command.Parameters.Add(new SqlParameter("@UserClassifierModelId", _classifierId));
                        command.Parameters.Add(new SqlParameter("@UserClassifierReviewId", ModelReviewId));
                        command.ExecuteNonQuery();
                    }
                    connection.Close();
                }
            }
            catch (Exception ex)
            {
                DataFactoryHelper.UpdateReviewJobLog(LogId, ReviewId, "Failed to save results", "", "ClassifierCommandV2", true, false);
                DataFactoryHelper.LogExceptionToFile(ex, ReviewId, LogId, "ClassifierCommandV2");
                return;
            }
        }

        private List<KeyValuePair<string, object>> MakeResumeInfo()
        {
            List<KeyValuePair<string, object>> resumeInfo = new List<KeyValuePair<string, object>>();
            if (BatchGuid != "") resumeInfo.Add(new KeyValuePair<string, object>("BatchGuid", BatchGuid));
            if (_classifierId != 0) resumeInfo.Add(new KeyValuePair<string, object>("ClassifierId", _classifierId));
            if (_sourceId != 0) resumeInfo.Add(new KeyValuePair<string, object>("SourceId", _sourceId));
            if (ModelReviewId != -1) resumeInfo.Add(new KeyValuePair<string, object>("ModelReviewId", ModelReviewId));
            if (_title != "") resumeInfo.Add(new KeyValuePair<string, object>("Title", _title));
            if (DataFile != "") resumeInfo.Add(new KeyValuePair<string, object>("DataFile", DataFile));
            if (LocalFileName != "") resumeInfo.Add(new KeyValuePair<string, object>("LocalFileName", LocalFileName));
            if (RunType != "") resumeInfo.Add(new KeyValuePair<string, object>("RunType", RunType));
            if (VecFile != "") resumeInfo.Add(new KeyValuePair<string, object>("VecFile", VecFile));
            if (ClfFile != "") resumeInfo.Add(new KeyValuePair<string, object>("ClfFile", ClfFile));
            if (ScoresFile != "") resumeInfo.Add(new KeyValuePair<string, object>("ScoresFile", ScoresFile));
            if (RemoteFolder != "") resumeInfo.Add(new KeyValuePair<string, object>("RemoteFolder", RemoteFolder));
            if (OpenAlexAutoUpdate == true) resumeInfo.Add(new KeyValuePair<string, object>("OpenAlexAutoUpdate", OpenAlexAutoUpdate));
            if (buildingNewModel == true) resumeInfo.Add(new KeyValuePair<string, object>("buildingNewModel", buildingNewModel));
            if (_mlModelName != "") resumeInfo.Add(new KeyValuePair<string, object>("_mlModelName", _mlModelName));
            if (_prompts != "") resumeInfo.Add(new KeyValuePair<string, object>("_prompts", _prompts));
            if (itemIdsForPdfFetching != "") resumeInfo.Add(new KeyValuePair<string, object>("itemIdsForPdfFetching", itemIdsForPdfFetching));
            return resumeInfo;
        }

        private void AddResumeInfoToDFH(DataFactoryHelper dfh)
        {
            List<KeyValuePair<string, object>> resumeInfo = MakeResumeInfo();
            dfh.resumeInfo = resumeInfo;
        }

        private void DoGetPdfs(int ReviewId, int ContactId)
        {
            int NewJobId = CanRunCheckAndMarkAsStarting(ReviewId, ContactId, "pdfs", ModelReviewId, _title);
            if (NewJobId == 0)
            {
                return;
            }
            if (!QueryDbAndSaveTempFileWithoutLabelsFromItemIds(ReviewId, NewJobId)) // there wasn't enough data
            {
                File.Delete(LocalFileName);
                return;
            }
            FireAndForget(ReviewId, NewJobId, ContactId);

        }
        public class ResultsRow
        {
            public int index { get; set; }
            public string input_doi { get; set; }
            public string normalised_doi { get; set; }
            public string status { get; set; }
            public string source { get; set; }
            public string path { get; set; }
            public string blob_name { get; set; }
            public string error { get; set; }
        }
        // This happens after the datafactory finishes and the pdfs are sitting in blob storage
        private void DownloadPdfFiles(int LogId, int ContactId, int ReviewId)
        {
            DataFactoryHelper.UpdateReviewJobLog(LogId, ReviewId, "Starting to save pdfs", "", "ClassifierCommandV2", true, false);

            // JT added this in case of catastrophic error somewhere that means that folderPrefix is empty, meaning we'd
            // delete every file in the storage area. That would be bad.
            if (ScoresFile.Length < 36) // i.e. it's at least a GUID long
            {
                throw new Exception("Too many blobs or folder prefix too short, not deleting remote files for safety");
            }

            string storageAccountKey = AzureSettings.blobConnection;
            var uri = new Uri(AzureSettings.productionBlobContainer);
            string containerName = uri.AbsolutePath.Trim('/');
            int count = 0;

            try
            {   // This gets a list of all the files in that part of blob storage. It includes the csv file as well as the pdfs.
                // We have to do a bit of extra work, as the pdfs are in a dynamically generated subfolder, so we can't just get the results.csv file or pdfs straight from the path.
                var container = new BlobServiceClient(storageAccountKey).GetBlobContainerClient(containerName);

                var fileNames = new List<string>();
                foreach (var page in container.GetBlobs(prefix: ScoresFile).AsPages(pageSizeHint: 4000))
                {
                    foreach (var blob in page.Values)
                    {
                        fileNames.Add(blob.Name);
                        if (fileNames.Count == 4000) break;
                    }

                    if (fileNames.Count == 4000) break;
                }

                var results = new List<ResultsRow>();

                // first, finding and downloading the results file. This contains the original doi and the path to the pdf file.
                foreach (string thisBlob in fileNames)
                {
                    if (Path.GetFileName(thisBlob) == ("results.csv"))
                    {
                        using (var stream = BlobOperations.DownloadBlobAsMemoryStream(storageAccountKey, containerName, thisBlob))
                        using (var reader = new StreamReader(stream))
                        using (var csv = new CsvHelper.CsvReader(reader))
                        {
                            csv.Read();
                            csv.ReadHeader();

                            while (csv.Read())
                                results.Add(csv.GetRecord<ResultsRow>());
                        }
                    }
                }
                // 2nd time through, download each pdf file, look it up in the results to find the doi, then look the doi up in TB_ITEM_, filtering by the list of ItemIds saved earlier
                foreach (string thisBlob in fileNames)
                {
                    if (thisBlob.EndsWith(".pdf"))
                    {
                        // first we find the dois (Yes, I guess there might be more than 1, though there shouldn't be!)
                        List<ResultsRow> matchingRows = results
                            .Where(row => row.path.Replace("pdfs/", "") == Path.GetFileName(thisBlob))
                            .ToList();

                        // we continue only if we can find a doi, though in theory we always will
                        if (matchingRows.Count > 0)
                        {
                            byte[] pdfBytes;
                            using (var stream = BlobOperations.DownloadBlobAsMemoryStream(storageAccountKey, containerName, thisBlob))
                            {
                                pdfBytes = stream.ToArray();
                            }
                            // we have a pdf successfully downloaded
                            if (pdfBytes.Length > 0 && !mightbeHtml(pdfBytes) && mightbePdf(pdfBytes))
                            {
                                using (SqlConnection connection = new SqlConnection(DataConnection.ConnectionString))
                                {
                                    connection.Open();
                                    // now go through each item that has that doi. Almost always just one, but doing it properly just in case.
                                    foreach (ResultsRow rr in matchingRows)
                                    {
                                        using (SqlCommand command = new SqlCommand("st_ItemsFromDoi", connection))
                                        {
                                            command.CommandType = System.Data.CommandType.StoredProcedure;
                                            command.Parameters.Add(new SqlParameter("@RevId", ReviewId));
                                            command.Parameters.Add(new SqlParameter("@ItemIdsForFilter", itemIdsForPdfFetching));
                                            command.Parameters.Add(new SqlParameter("@Doi", rr.input_doi));
                                            using (Csla.Data.SafeDataReader reader = new Csla.Data.SafeDataReader(command.ExecuteReader()))
                                            {
                                                while (reader.Read())
                                                {
                                                    Int64 currentItemId = reader.GetInt64("ITEM_ID");
                                                    if (currentItemId > 0)
                                                    {
                                                        ItemDocumentSaveBinCommand ids = new ItemDocumentSaveBinCommand(
                                                            currentItemId,
                                                            "Auto-downloaded from " + rr.source,
                                                            ".pdf",
                                                            pdfBytes);
                                                        ids.doItNow();
                                                        count++;
                                                    }
                                                }
                                                command.Cancel();
                                            }
                                        }
                                    }
                                    connection.Close();
                                }
                            }
                            BlobOperations.DeleteIfExists(blobConnection, "eppi-reviewer-data", thisBlob); // we've saved this one now, so delete so that it doesn't get picked up if this process is restarted
                        }
                    }
                }
                // 3rd time through to delete the files. (You might wonder why we don't do this as we go, but there are a few additional files to delete beyond the pdfs.)
                foreach (string thisBlob in fileNames)
                {
                    BlobOperations.DeleteIfExists(blobConnection, "eppi-reviewer-data", thisBlob);
                }
                DataFactoryHelper.UpdateReviewJobLog(LogId, ReviewId, "Ended", count.ToString() + " pdfs downloaded and saved. Ended.", "ClassifierCommandV2", true, true);
            }
            catch (Exception ex)
            {
                DataFactoryHelper.UpdateReviewJobLog(LogId, ReviewId, "Failed to save pdfs", "", "ClassifierCommandV2", true, false);
                DataFactoryHelper.LogExceptionToFile(ex, ReviewId, LogId, "ClassifierCommandV2");
            }
        }


        static bool mightbePdf(byte[] bytes) =>
        bytes != null &&
        bytes.Length >= 5 &&
        Encoding.ASCII.GetString(bytes, 0, 5) == "%PDF-";

    static bool mightbeHtml(byte[] bytes)
    {
        if (bytes == null || bytes.Length == 0) return false;

        // Check an initial portion; HTML is text, so UTF-8 is a common default.
        string text = Encoding.UTF8.GetString(bytes, 0, Math.Min(bytes.Length, 1024))
            .TrimStart('\uFEFF', ' ', '\t', '\r', '\n');

        return text.StartsWith("<!doctype html", StringComparison.OrdinalIgnoreCase)
            || text.StartsWith("<html", StringComparison.OrdinalIgnoreCase);
    }


    /*************************************************************************************************
     * *********************************** END NEW REFACTORED VERSION ********************************
     * **********************************************************************************************/

    private void DeleteModel()
        {
            using (SqlConnection connection = new SqlConnection(DataConnection.ConnectionString))
            {
                connection.Open();

                using (SqlCommand command = new SqlCommand("st_ClassifierDeleteModel", connection))
                {
                    command.CommandType = System.Data.CommandType.StoredProcedure;
                    command.Parameters.Add(new SqlParameter("@REVIEW_ID", RevInfo.ReviewId));
                    command.Parameters.Add(new SqlParameter("@MODEL_ID", _classifierId));
                    command.ExecuteNonQuery();
                }
                connection.Close();
            }
            //SG Feb 2025 removed try...catch here as it's OK to let the controller do the catch and log
            List<BlobInHierarchy> list = BlobOperations.Blobfilenames(blobConnection, "eppi-reviewer-data", RemoteFolder);

            // JT added this in case of catastrophic error somewhere that means that folderPrefix is empty, meaning we'd
            // delete every file in the storage area. That would be bad.
            if (list.Count > 50 || RemoteFolder.Length < 17)
            {
                throw new Exception("Too many blobs or folder prefix too short, not deleting remote files for safety");
            }
            foreach (var toDel in list)
            {
                Console.WriteLine("Will delete " + toDel.BlobName);
                BlobOperations.DeleteIfExists(blobConnection, "eppi-reviewer-data", toDel.BlobName);
            }
        }

        private double GetSafeValue(string data)
        {

            if (data == "1" || data == "1.0" || data == "1.000000000000000000")
            {
                data = "0.99999999";
            }
            else if (data == "0" || data == "0.000000000000000000")
            {
                data = "0.00000001";
            }
            //else if (data.Length > 2 && data.Contains("E"))
            //{
            //	double dbl = 0;
            //	double.TryParse(data, out dbl);
            //	//if (dbl == 0.0) throw new Exception("Gotcha!");
            //	if (dbl < 0.000001) dbl = 0.000001;

            //             data = dbl.ToString("F10");
            //}
            double res = Convert.ToDouble(data);
            if (res < 0.00000001) res = 0.00000001;
            else if (res > 0.99999999) res = 0.99999999;
            return res;
        }
        public static void WriteDataLineInFileToUpload(string ItemIdSt, string Title, string Abstract, string Label, System.IO.StreamWriter file)
        {
            //int MaxLineLength = 15000;//9000;
            //if (ItemIdSt.Length + Title.Length + Abstract.Length + Label.Length + 6 > MaxLineLength)
            //{
            //    //Accoding to in-house testing Azure file parser can't handle files with one or more lines longer than ~16000 chars,
            //    //so we'll truncate the Abstract, when needed
            //    int offset = ItemIdSt.Length + Title.Length + Label.Length + 6;
            //    int maxAbstractLen = MaxLineLength - offset;
            //    Abstract = Abstract.Substring(0, maxAbstractLen);
            //    int lastSpaceIndex = Abstract.LastIndexOf(" ");
            //    if (lastSpaceIndex != -1)
            //    {
            //        Abstract = Abstract.Substring(0, lastSpaceIndex);
            //    }
            //}
            if (Label == "")
            {
                file.WriteLine(ItemIdSt + "\t" +
                    Title + "\t" +
                    Abstract);
            }
            else
            {
                file.WriteLine(ItemIdSt + "\t" +
                    Title + "\t" +
                    Abstract + "\t" +
                    Label);
            }
        }
        public void WriteDOILineInFileToUpload(string doi, Int64 itemId, System.IO.StreamWriter file)
        {
            if (!string.IsNullOrEmpty(doi))
            {
                file.WriteLine(doi);
                ItemIdsAndDois.Add(new KeyValuePair<long, string>(itemId, doi));
            }
        }

        public static string CleanText(Csla.Data.SafeDataReader reader, string field)
        {
            string text = reader.GetString(field);

            // Strip all HTML.
            text = Regex.Replace(text, "<[^<>]+>", "");

            // Strip numbers.
            //text = Regex.Replace(text, "[0-9]+", "number");

            // Strip urls.
            text = Regex.Replace(text, @"(http|https)://[^\s]*", "httpaddr");

            // Strip email addresses.
            text = Regex.Replace(text, @"[^\s]+@[^\s]+", "emailaddr");

            // Strip dollar sign.
            text = Regex.Replace(text, "[$]+", "dollar");

            // Strip usernames.
            text = Regex.Replace(text, @"@[^\s]+", "username");

            // Strip annoying punctuation and tabs
            text = text.Replace("'", " ").Replace("\"", " ").Replace(",", " ").Replace("\t", " ");

            // Strip newlines
            text = text.Replace(Environment.NewLine, " ").Replace("\n\r", " ").Replace("\n", " ").Replace("\r", " ");

            return text;

            // Tokenize and also get rid of any punctuation
            //return text.Split(" @$/#.-:&*+=[]?!(){},''\">_<;%\\".ToCharArray());
        }


        static string blobConnection = AzureSettings.blobConnection;

        //vals we can remove from config files? (Aug 2024)
        //static string BaseUrlScoreModel = AzureSettings.BaseUrlScoreModel;
        //static string apiKeyScoreModel = AzureSettings.apiKeyScoreModel;
        //static string BaseUrlBuildModel = AzureSettings.BaseUrlBuildModel;
        //static string apiKeyBuildModel = AzureSettings.apiKeyBuildModel;
        //static string BaseUrlScoreNewRCTModel = AzureSettings.BaseUrlScoreNewRCTModel;
        //static string apiKeyScoreNewRCTModel = AzureSettings.apiKeyScoreNewRCTModel;// Cochrane RCT Classifier v.2 (ensemble) blob storage

# if !ER4
        public void ResumeJob(ER_Web.Services.RawTaskToResume rttr)
        {
            try
            {
                List<string> supportedResumePoints = new List<string>();
                supportedResumePoints.Add("Cancelled before data-fetch");//apply job, on OA auto update feed - index = 0
                supportedResumePoints.Add("Cancelled during data-fetch");//apply job, on OA auto update feed - index = 1
                supportedResumePoints.Add("Cancelled before upload");//any - index = 2
                supportedResumePoints.Add("Cancelled after upload");//any - index = 3
                supportedResumePoints.Add("Cancelled before DF");//any - index = 4
                supportedResumePoints.Add("Cancelled during DF");//any - index = 5
                supportedResumePoints.Add("Cancelled after DF");//any - index = 6
                supportedResumePoints.Add("Cancelled after Downloading results");//any - files should still be in the blob  - index = 7

                int index = supportedResumePoints.FindIndex(f => f == rttr.CancelState);
                if (index == -1) return;//cancelled at a not-supported stage
                List<KeyValuePair<string, object>> paramsToResume = DigestParameters(rttr);
                if (index <= 3)
                {//resume from before DF, we didn't trigger the DF job
                    ResumeFromBeforeDataFactory(rttr);
                }
                else if (index == 4)
                {//resume from monitoring the DF job
                    Task.Run(() => ResumeAtDataFactory(rttr, paramsToResume));
                }
                else if (index == 5)
                {//resume from monitoring the DF job
                    Task.Run(() => ResumeAtDataFactoryRunning(rttr, paramsToResume));
                }
                else
                {//after DF, resume from there
                    AfterDataFactory(rttr.ReviewId, rttr.JobId, rttr.ContactId);
                }
            }
            catch (Exception ex)
            {
                DataFactoryHelper.UpdateReviewJobLog(rttr.JobId, rttr.ReviewId, "Failed to ResumeJob", "", "ClassifierCommandV2", true, false);
                DataFactoryHelper.LogExceptionToFile(ex, rttr.ReviewId, rttr.JobId, "ClassifierCommandV2");
                return;
            }
        }
        private List<KeyValuePair<string, object>> DigestParameters(ER_Web.Services.RawTaskToResume rttr)
        {
            List<KeyValuePair<string, object>> paramsToResume = rttr.GetParamsList();
            //string pipelineName = "";
            foreach (KeyValuePair<string, object> kvp in paramsToResume)
            {
                switch (kvp.Key)
                {
                    case "BatchGuid":
                        BatchGuid = kvp.Value.ToString();
                        break;
                    case "ClassifierId":
                        int.TryParse(kvp.Value.ToString(), out _classifierId);
                        break;
                    case "SourceId":
                        int.TryParse(kvp.Value.ToString(), out _sourceId);
                        break;
                    case "ModelReviewId":
                        int.TryParse(kvp.Value.ToString(), out ModelReviewId);
                        break;
                    case "Title":
                        _title = kvp.Value.ToString();
                        break;
                    case "DataFile":
                        DataFile = kvp.Value.ToString();
                        break;
                    case "LocalFileName":
                        LocalFileName = kvp.Value.ToString();
                        break;
                    case "RunType":
                        RunType = kvp.Value.ToString();
                        break;//
                    case "VecFile":
                        VecFile = kvp.Value.ToString();
                        break;
                    case "ClfFile":
                        ClfFile = kvp.Value.ToString();
                        break;
                    case "ScoresFile":
                        ScoresFile = kvp.Value.ToString();
                        break;
                    //case "pipelineName":
                    //    pipelineName = kvp.Value.ToString();
                    //    break;
                    case "RemoteFolder":
                        RemoteFolder = kvp.Value.ToString();
                        break;
                    case "OpenAlexAutoUpdate":
                        OpenAlexAutoUpdate = kvp.Value.ToString() == "True" ? true : false;
                        break;
                    case "buildingNewModel":
                        buildingNewModel = kvp.Value.ToString() == "True" ? true : false;
                        break;
                    case "_mlModelName":
                        _mlModelName = kvp.Value.ToString();
                        break;
                    case "_prompts":
                        _prompts = kvp.Value.ToString();
                        break;
                    case "itemIdsForPdfFetching":
                        itemIdsForPdfFetching = kvp.Value.ToString();
                        break;
                    default: break;
                }
            }
            return paramsToResume;
        }
        private void ResumeFromBeforeDataFactory(ER_Web.Services.RawTaskToResume rttr)
        {
            Task.Run(() => FireAndForget(rttr.ReviewId, rttr.JobId, rttr.ContactId));
        }
        private async void ResumeAtDataFactory(ER_Web.Services.RawTaskToResume rttr, List<KeyValuePair<string, object>> paramsToResume)
        {
            Dictionary<string, object> parameters = GetAdfParameters(RunType);
            bool DFresult = await RunDataFactoryJobAsync(rttr.ReviewId, rttr.JobId, parameters);
            if (DFresult) //if DF didn't work, we trust the reason was logged appropriately either in DFHelper or in RunDataFactoryJobAsync
            {
                AfterDataFactory(rttr.ReviewId, rttr.JobId, rttr.ContactId);
            }
            else //DF did not work
            {
                if (RunType == "TrainClassifier")
                {
                    UndoChangesToClassifierRecord(rttr.JobId, true);
                }
            }
        }
        private void ResumeAtDataFactoryRunning(ER_Web.Services.RawTaskToResume rttr, List<KeyValuePair<string, object>> paramsToResume)
        {
            bool res = false;
            if (rttr.DataFactoryRunId != null)
            {
                res = innerResumeAtDataFactoryRunning(rttr, paramsToResume);
            }
            if (res == true)
            {
                AfterDataFactory(rttr.ReviewId, rttr.JobId, rttr.ContactId);
            }
            else //DF did not work
            {
                if (RunType == "TrainClassifier")
                {
                    UndoChangesToClassifierRecord(rttr.JobId, true);
                }
            }
        }
        private bool innerResumeAtDataFactoryRunning(ER_Web.Services.RawTaskToResume rttr, List<KeyValuePair<string, object>> paramsToResume)
        {
            try
            {
                string pipelineName = "";
                var found = paramsToResume.Find(f => f.Key == "pipelineName");
                if (found.Key != "") pipelineName = found.Value.ToString();
                else return false;

                DataFactoryHelper DFH = new DataFactoryHelper();
                DFH.resumeInfo = paramsToResume;
                //var a = this.GetAdfParameters(RunType);
                bool res = (DFH.ResumeDataFactoryProcessV2(
                        pipelineName, rttr.DataFactoryRunId, rttr.ReviewId, rttr.JobId, "ClassifierCommandV2", this.CancelToken)
                    ).GetAwaiter().GetResult();
                return res;
            }
            catch (Exception ex)
            {
                DataFactoryHelper.UpdateReviewJobLog(rttr.JobId, rttr.ReviewId, "Failed at resuming/monitoring DF job", "", "ClassifierCommandV2", true, false);
                DataFactoryHelper.LogExceptionToFile(ex, rttr.ReviewId, rttr.JobId, "ClassifierCommandV2");
                return false;
            }
        }
#endif
#endif

    }
}


public class SVMModel2
{
    public double accuracy { get; set; }
    public double auc { get; set; }
    public double precision { get; set; }
    public double recall { get; set; }

}


// results from Sam's decision model build
public class metricsJson
{
    public Contract contract { get; set; }
    public Evaluation evaluation { get; set; }
    public int evaluation_manual_review { get; set; }
    public string evaluation_note { get; set; }
    public Initial_Manual_Review initial_manual_review { get; set; }
    public int input_papers { get; set; }
    public string input_sha256 { get; set; }
    public int manual_review_papers { get; set; }
    public string mode { get; set; }
    public Reflection_Usage[] reflection_usage { get; set; }
    public int scored_papers { get; set; }
    public string select_threshold_plot { get; set; }
    public Selection selection { get; set; }
    public string settings_sha256 { get; set; }
    public Splits splits { get; set; }
    public object threshold { get; set; }
}

public class Contract
{
    public int format_version { get; set; }
    public string[] grades { get; set; }
    public int[] label_ids { get; set; }
    public string model { get; set; }
    public string precision { get; set; }
    public string prompt_layout { get; set; }
    public string revision { get; set; }
    public string sglang_revision { get; set; }
    public float temperature { get; set; }
}

public class Evaluation
{
    public Seed seed { get; set; }
    public Selected selected { get; set; }
}

public class Seed
{
    public float average_precision { get; set; }
    public int manual_review_additional { get; set; }
    public int manual_review_negatives { get; set; }
    public int negatives { get; set; }
    public int negatives_review_including_manual { get; set; }
    public int papers { get; set; }
    public int positives { get; set; }
    public Retrospective_Full_Recall retrospective_full_recall { get; set; }
    public float roc_auc { get; set; }
    public int scorable_papers { get; set; }
    public int total_review_including_manual { get; set; }
}

public class Retrospective_Full_Recall
{
    public float cutoff { get; set; }
    public int negatives_retained { get; set; }
    public float recall { get; set; }
    public int total { get; set; }
    public int total_retained { get; set; }
}

public class Selected
{
    public float average_precision { get; set; }
    public int manual_review_additional { get; set; }
    public int manual_review_negatives { get; set; }
    public int negatives { get; set; }
    public int negatives_review_including_manual { get; set; }
    public int papers { get; set; }
    public int positives { get; set; }
    public Retrospective_Full_Recall1 retrospective_full_recall { get; set; }
    public float roc_auc { get; set; }
    public int scorable_papers { get; set; }
    public Selection_Cutoff_Applied selection_cutoff_applied { get; set; }
    public int total_review_including_manual { get; set; }
}

public class Retrospective_Full_Recall1
{
    public float cutoff { get; set; }
    public int negatives_retained { get; set; }
    public float recall { get; set; }
    public int total { get; set; }
    public int total_retained { get; set; }
}

public class Selection_Cutoff_Applied
{
    public float cutoff { get; set; }
    public int negatives_retained { get; set; }
    public float recall { get; set; }
    public int total { get; set; }
    public int total_retained { get; set; }
}

public class Initial_Manual_Review
{
}

public class Selection
{
    public int candidate_count { get; set; }
    public bool evaluation_used_for_selection { get; set; }
    public string gepa_best_candidate { get; set; }
    public string instruction { get; set; }
    public string key { get; set; }
    public Metrics metrics { get; set; }
    public int proposals_requested { get; set; }
    public bool selection_reuses_development { get; set; }
    public string split { get; set; }
}

public class Metrics
{
    public float average_precision { get; set; }
    public int negatives { get; set; }
    public int papers { get; set; }
    public int positives { get; set; }
    public Retrospective_Full_Recall2 retrospective_full_recall { get; set; }
    public float roc_auc { get; set; }
}

public class Retrospective_Full_Recall2
{
    public float cutoff { get; set; }
    public int negatives_retained { get; set; }
    public float recall { get; set; }
    public int total { get; set; }
    public int total_retained { get; set; }
}

public class Splits
{
    public Development development { get; set; }
    public Evaluation1 evaluation { get; set; }
    public Selection1 selection { get; set; }
    public Unused unused { get; set; }
}

public class Development
{
    public int papers { get; set; }
    public int positives { get; set; }
}

public class Evaluation1
{
    public int papers { get; set; }
    public int positives { get; set; }
}

public class Selection1
{
    public int papers { get; set; }
    public int positives { get; set; }
}

public class Unused
{
    public int papers { get; set; }
    public int positives { get; set; }
}

public class Reflection_Usage
{
    public int input_tokens { get; set; }
    public Input_Tokens_Details input_tokens_details { get; set; }
    public int output_tokens { get; set; }
    public Output_Tokens_Details output_tokens_details { get; set; }
    public int total_tokens { get; set; }
}

public class Input_Tokens_Details
{
    public int cache_write_tokens { get; set; }
    public int cached_tokens { get; set; }
}

public class Output_Tokens_Details
{
    public int reasoning_tokens { get; set; }
}
