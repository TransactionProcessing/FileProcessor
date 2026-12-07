using TransactionProcessing.UnionResults;

namespace FileProcessor.IntegrationTesting.Helpers.FileProcessor.IntegrationTests.Steps;

using Client;
using DataTransferObjects;
using DataTransferObjects.Requests;
using DataTransferObjects.Responses;
using TransactionProcessing.Shared.IntegrationTesting;
using Shouldly;
using FileProfileModel = global::FileProcessor.Models.FileProfile;

public class FileProcessorSteps
{
    private readonly IFileProcessorClient FileProcessorClient;

    public FileProcessorSteps(IFileProcessorClient fileProcessorClient)
    {
        this.FileProcessorClient = fileProcessorClient;
    }

    public String WriteDileToDisk(String fileName, String fileData)
    {
        Directory.CreateDirectory("/home/runner/specflow");
        String filepath = $"/home/runner/specflow/{fileName}";
        // Should have the whole file here
        using (StreamWriter sw = new StreamWriter(filepath))
        {
            sw.WriteAsync(fileData);
        }

        return filepath;
    }

    public async Task<Guid> GivenIUploadThisFileForProcessing(String accessToken, String filePath, Byte[] fileData, EstateDetails1 estateDetails, UploadFileRequest uploadFileRequest)
    {
        Result<Guid> uploadFileResult = await this.FileProcessorClient.UploadFile(accessToken,
                                                                Path.GetFileName(filePath),
                                                                fileData,
                                                                uploadFileRequest,
                                                                CancellationToken.None);
        uploadFileResult.IsSuccess().ShouldBeTrue();
        Guid fileId = uploadFileResult.GetValueOrThrow();
        fileId.ShouldNotBe(Guid.Empty);

        estateDetails.AddUploadedFile(new FileImportLogFile
        {
            FileId = fileId,
            OriginalFileName = Path.GetFileName(filePath),
        });

        await Retry.For(async () =>
                        {
                            Result<FileDetails> getFileResult =
                                await this.FileProcessorClient.GetFile(accessToken, estateDetails.EstateDetails.EstateId, fileId, CancellationToken.None);
                            getFileResult.IsSuccess().ShouldBeTrue(
                                $"GetFile failed for file {fileId} in estate {estateDetails.EstateDetails.EstateId}: "
                                + (getFileResult.GetErrorMessage() ?? "The API returned no error details."));
                            FileDetails? fileDetails = getFileResult.GetValueOrThrow();
                            fileDetails.ShouldNotBeNull();

                            if (!fileDetails.ProcessingCompleted && !fileDetails.IsRejected)
                            {
                                Console.WriteLine(this.FormatFileDetails(fileDetails));
                            }

                            (fileDetails.ProcessingCompleted || fileDetails.IsRejected).ShouldBeTrue();
                        }, TimeSpan.FromMinutes(15),
                        TimeSpan.FromSeconds(30));

        return fileId;
    }

    private String FormatFileDetails(FileDetails fileDetails)
    {
        String summary = fileDetails.ProcessingSummary == null
                             ? "null"
                             : $"total={fileDetails.ProcessingSummary.TotalLines}, "
                               + $"successful={fileDetails.ProcessingSummary.SuccessfullyProcessedLines}, "
                               + $"failed={fileDetails.ProcessingSummary.FailedLines}, "
                               + $"ignored={fileDetails.ProcessingSummary.IgnoredLines}, "
                               + $"rejected={fileDetails.ProcessingSummary.RejectedLines}, "
                               + $"notProcessed={fileDetails.ProcessingSummary.NotProcessedLines}";

        String lines = fileDetails.FileLines == null
                           ? "null"
                           : String.Join(Environment.NewLine,
                                         fileDetails.FileLines.Select(line =>
                                             $"  line={line.LineNumber}, result={line.ProcessingResult}, "
                                             + $"transactionId={line.TransactionId}, rejectionReason={line.RejectionReason ?? "<none>"}, "
                                             + $"data={line.LineData}"));

        return $"[File processing state] fileId={fileDetails.FileId}, "
               + $"processingCompleted={fileDetails.ProcessingCompleted}, "
               + $"estateId={fileDetails.EstateId}, merchantId={fileDetails.MerchantId}, "
               + $"fileProfileId={fileDetails.FileProfileId}, fileImportLogId={fileDetails.FileImportLogId}, "
               + $"summary=[{summary}], lines={Environment.NewLine}{lines}";
    }

    public async Task<Result<List<FileProfileModel>>> GetFileProfiles(String accessToken, CancellationToken cancellationToken)
    {
        return await this.FileProcessorClient.GetFileProfiles(accessToken, cancellationToken);
    }

    public async Task<Result<FileProfileModel>> GetFileProfile(String accessToken, Guid fileProfileId, CancellationToken cancellationToken)
    {
        return await this.FileProcessorClient.GetFileProfile(accessToken, fileProfileId, cancellationToken);
    }

    public async Task<Result<FileProfileModel>> CreateFileProfile(String accessToken, CreateFileProfileRequest request, CancellationToken cancellationToken)
    {
        return await this.FileProcessorClient.CreateFileProfile(accessToken, request, cancellationToken);
    }

    public async Task<Result> UpdateFileProfile(String accessToken, Guid fileProfileId, UpdateFileProfileRequest request, CancellationToken cancellationToken)
    {
        return await this.FileProcessorClient.UpdateFileProfile(accessToken, fileProfileId, request, cancellationToken);
    }

    public async Task<Result> ArchiveFileProfile(String accessToken, Guid fileProfileId, CancellationToken cancellationToken)
    {
        return await this.FileProcessorClient.ArchiveFileProfile(accessToken, fileProfileId, cancellationToken);
    }

    public async Task GivenIUploadThisFileForProcessingAnErrorShouldBeReturnedIndicatingTheFileIsADuplicate(String accessToken,
                                                                                                            String filePath,
                                                                                                            Byte[] fileData,
                                                                                                            UploadFileRequest uploadFileRequest) {
        Result<Guid> result = await this.FileProcessorClient.UploadFile(accessToken, Path.GetFileName(filePath), fileData, uploadFileRequest, CancellationToken.None);
        result.IsSuccess().ShouldBeFalse();
    }

    public async Task WhenIGetTheImportLogsBetweenAndTheFollowingDataIsReturned(String accessToken, String startDateString, String endDateString, String estateName, List<EstateDetails1> estateDetailsList, List<(DateTime, Int32)> expectedImportLogs)
    {
        DateTime queryStartDate = ReqnrollTableHelper.GetDateForDateString(startDateString, DateTime.Now);
        DateTime queryEndDate = ReqnrollTableHelper.GetDateForDateString(endDateString, DateTime.Now);
        EstateDetails1 estate = estateDetailsList.SingleOrDefault(e => e.EstateDetails.EstateName == estateName);
        estate.ShouldNotBeNull();

        PagingRequest pagingRequest = new(1, 50, Client.SortDirection.Descending);

        await Retry.For(async () => {
                            Result<FileImportLogList> getFileImportLogsResult = await this.FileProcessorClient.GetFileImportLogs(accessToken,
                                                                                                               estate.EstateDetails.EstateId,
                                                                                                               DateOnly.FromDateTime(queryStartDate),
                                                                                                               DateOnly.FromDateTime(queryEndDate),
                                                                                                               null,
                                                                                                               pagingRequest,
                                                                                                               CancellationToken.None);
                            getFileImportLogsResult.IsSuccess().ShouldBeTrue();
                            FileImportLogList importLogList = getFileImportLogsResult.GetValueOrThrow();
                            importLogList.ShouldNotBeNull();
                            importLogList.FileImportLogs.ShouldNotBeNull();
                            importLogList.FileImportLogs.ShouldNotBeEmpty();

                            foreach ((DateTime, Int32) expectedImportLog in expectedImportLogs)
                            {
                                // Find the import log now
                                FileImportLog? importLog = importLogList.FileImportLogs.SingleOrDefault(fil => fil.ImportLogDate == DateOnly.FromDateTime(expectedImportLog.Item1.Date) && fil.FileCount == expectedImportLog.Item2);
                                importLog.ShouldNotBeNull();
                            }
                        });
    }

    public async Task WhenIGetTheImportLogForTheFollowingFileInformationIsReturned(String accessToken, String estateName, String startDate, List<EstateDetails1> estateDetailsList, List<(String, Guid)> expectedFiles)
    {
        EstateDetails1 estate = estateDetailsList.SingleOrDefault(e => e.EstateDetails.EstateName == estateName);
        estate.ShouldNotBeNull();

        PagingRequest pagingRequest = new(1, 50, Client.SortDirection.Descending);

        DateTime queryStartDate = ReqnrollTableHelper.GetDateForDateString(startDate, DateTime.Now);
        Result<FileImportLogList> importLogListResult = await this.FileProcessorClient.GetFileImportLogs(accessToken,
                                                                                           estate.EstateDetails.EstateId,
                                                                                           DateOnly.FromDateTime(queryStartDate),
                                                                                           DateOnly.FromDateTime(queryStartDate),
                                                                                           null,
                                                                                           pagingRequest,
                                                                                           CancellationToken.None);
        importLogListResult.IsSuccess().ShouldBeTrue();
        FileImportLogList importLogList = importLogListResult.GetValueOrThrow();
        importLogList.ShouldNotBeNull();
        importLogList.FileImportLogs.ShouldHaveSingleItem();

        Guid fileImportLogId = importLogList.FileImportLogs.Single().FileImportLogId;
        Result<FileImportLog> getImportLogResult = await this.FileProcessorClient.GetFileImportLog(accessToken,
                                                                                      fileImportLogId,
                                                                                      estate.EstateDetails.EstateId,
                                                                                      null,
                                                                                      CancellationToken.None);
        getImportLogResult.IsSuccess().ShouldBeTrue();
        FileImportLog fileImportLog = getImportLogResult.GetValueOrThrow();
        fileImportLog.ShouldNotBeNull();
        fileImportLog.Files.ShouldNotBeNull();
        fileImportLog.Files.ShouldNotBeEmpty();

        foreach ((String, Guid) expectedFile in expectedFiles)
        {
            FileImportLogFile file = fileImportLog.Files.SingleOrDefault(f => f.OriginalFileName == expectedFile.Item1 && f.MerchantId == expectedFile.Item2);

            file.ShouldNotBeNull();
            estate.AddFileImportLogFile(file);
        }
    }

    public async Task WhenIGetTheImportLogForEstateTheDateOnTheImportLogIs(String accessToken, String estateName, String expectedDateString, List<EstateDetails1> estateDetailsList)
    {

        EstateDetails1 estate = estateDetailsList.SingleOrDefault(e => e.EstateDetails.EstateName == estateName);
        estate.ShouldNotBeNull();

        DateTime expectedDate = ReqnrollTableHelper.GetDateForDateString(expectedDateString, DateTime.Now);

        PagingRequest pagingRequest = new(1, 50, Client.SortDirection.Descending);
        Result<FileImportLogList> getFileImportLogsResult = await this.FileProcessorClient.GetFileImportLogs(accessToken,
                                                                                         estate.EstateDetails.EstateId,
                                                                                         DateOnly.FromDateTime(expectedDate.AddDays(-1)),
                                                                                         DateOnly.FromDateTime(DateTime.Now),
                                                                                         null,
                                                                                         pagingRequest,
                                                                                         CancellationToken.None);

        getFileImportLogsResult.IsSuccess().ShouldBeTrue();
        FileImportLogList? importLogs = getFileImportLogsResult.GetValueOrThrow();

        FileImportLog i = importLogs.FileImportLogs.SingleOrDefault(x => x.ImportLogDate == DateOnly.FromDateTime(expectedDate.Date));
        i.ShouldNotBeNull();
    }

    public async Task WhenIGetTheFileForEstateTheFollowingFileInformationIsReturned(String accessToken, String fileName, String estateName, List<EstateDetails1> estateDetailsList, ReqnrollExtensions.FileProcessingSummary fileSummary){
        EstateDetails1 estate = estateDetailsList.SingleOrDefault(e => e.EstateDetails.EstateName == estateName);
        estate.ShouldNotBeNull();

        Guid fileId = estate.GetFileId(fileName);

        await Retry.For(async () =>
                        {
                            Result<FileDetails> getFileResult = await this.FileProcessorClient.GetFile(accessToken, estate.EstateDetails.EstateId, fileId, CancellationToken.None);
                            getFileResult.IsSuccess().ShouldBeTrue();
                            FileDetails fileDetails = getFileResult.GetValueOrThrow();
                            fileDetails.ShouldNotBeNull();

                            fileDetails.ProcessingCompleted.ShouldBe(fileSummary.ProcessingCompleted);
                            fileDetails.FileLines.Count.ShouldBe(fileSummary.NumberOfLines);
                            fileDetails.ProcessingSummary.TotalLines.ShouldBe(fileSummary.TotaLines);
                            fileDetails.ProcessingSummary.SuccessfullyProcessedLines.ShouldBe(fileSummary.SuccessfulLines);
                            fileDetails.ProcessingSummary.IgnoredLines.ShouldBe(fileSummary.IgnoredLines);
                            fileDetails.ProcessingSummary.FailedLines.ShouldBe(fileSummary.FailedLines);
                            fileDetails.ProcessingSummary.NotProcessedLines.ShouldBe(fileSummary.NotProcessedLines);
                        }, TimeSpan.FromMinutes(4), TimeSpan.FromSeconds(30));
    }

    public async Task WhenIGetTheFileForEstateTheFollowingFileLinesAreReturned(String accessToken, String fileName, String estateName, List<EstateDetails1> estateDetailsList, List<ReqnrollExtensions.FileLineDetails> fileLineDetails){
        EstateDetails1 estate = estateDetailsList.SingleOrDefault(e => e.EstateDetails.EstateName == estateName);
        estate.ShouldNotBeNull();

        Guid fileId = estate.GetFileId(fileName);

        await Retry.For(async () => {
                            Result<FileDetails> getFileResult = await this.FileProcessorClient.GetFile(accessToken, estate.EstateDetails.EstateId, fileId, CancellationToken.None);
                            getFileResult.IsSuccess().ShouldBeTrue();
                            FileDetails fileDetails = getFileResult.GetValueOrThrow();
                            fileDetails.ShouldNotBeNull();

                            foreach (ReqnrollExtensions.FileLineDetails fileLineDetail in fileLineDetails){

                                FileLine? lineToVerify = fileDetails.FileLines.SingleOrDefault(fl => fl.LineNumber == fileLineDetail.LineNumber);
                                lineToVerify.ShouldNotBeNull();
                                lineToVerify.LineData.ShouldBe(fileLineDetail.LineData);
                                lineToVerify.ProcessingResult.ShouldBe(fileLineDetail.ProcessingResult);
                            }
                        },
                        TimeSpan.FromMinutes(4),
                        TimeSpan.FromSeconds(30));
    }

    public async Task WhenIGetTheFileForEstateItIsRejectedForExceedingTheDetailRowLimit(String accessToken,
                                                                                           String fileName,
                                                                                           String estateName,
                                                                                           List<EstateDetails1> estateDetailsList)
    {
        EstateDetails1 estate = estateDetailsList.SingleOrDefault(e => e.EstateDetails.EstateName == estateName);
        estate.ShouldNotBeNull();

        Guid fileId = estate.GetFileId(fileName);

        await Retry.For(async () =>
                        {
                            Result<FileDetails> getFileResult = await this.FileProcessorClient.GetFile(accessToken, estate.EstateDetails.EstateId, fileId, CancellationToken.None);
                            getFileResult.IsSuccess().ShouldBeTrue();
                            FileDetails fileDetails = getFileResult.GetValueOrThrow();
                            fileDetails.ShouldNotBeNull();
                            fileDetails.IsRejected.ShouldBeTrue();
                            fileDetails.RejectionCode.ShouldBe("MaximumDetailRecordsExceeded");
                            fileDetails.ObservedDetailRecordCount.ShouldBe(1001);
                            fileDetails.MaximumDetailRecordCount.ShouldBe(1000);
                            fileDetails.FileLines.ShouldBeEmpty();
                        }, TimeSpan.FromMinutes(4), TimeSpan.FromSeconds(30));
    }
}
