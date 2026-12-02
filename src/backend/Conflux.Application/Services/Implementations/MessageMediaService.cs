using Conflux.Application.Dto;
using Conflux.Application.FileFormats;
using Conflux.Application.Options;
using Conflux.Domain;
using Conflux.Domain.Repositories;
using FileSignatures;
using FileSignatures.Formats;
using Humanizer;
using Microsoft.Extensions.Options;

namespace Conflux.Application.Services.Implementations;

public sealed class MessageMediaService(
    IFileFormatInspector fileFormatInspector,
    IBlobStorage blobStorage,
    ILogger<MessageMediaService> logger,
    IOptions<MediaOptions> mediaOptions
) : IMessageMediaService {
    private readonly MediaOptions _options = mediaOptions.Value;
    
    public async Task<Result<AttachmentUploadResult[]>> UploadAttachments(
        IReadOnlyCollection<UploadFile> files, 
        CancellationToken cancellationToken = default
    ) {
        if (files.Count == 0) return Result<AttachmentUploadResult[]>.Success([]);
        
        AttachmentUploadResult[] results = new AttachmentUploadResult[files.Count];
        
        // validate file formats.
        try {
            foreach ((int i, (string fileName, Stream stream)) in files.Index()) {
                if (stream.Length > _options.MaxMessageAttachmentSize) {
                    return Errors.ValidationErrorsOccurred(new() {
                        [$"{nameof(files)}[{i}]"] = [
                            $"Size of attachment index {i} must be smaller or equals to {_options.MaxMessageAttachmentSize.Bytes().Humanize()} ({_options.MaxMessageAttachmentSize} bytes).",
                        ],
                    });
                }
                
                // TODO: antivirus scan user uploaded file.
                FileFormat? fileFormat = fileFormatInspector.DetermineFileFormat(stream);

                if (fileFormat is Executable) {
                    return Errors.ValidationErrorsOccurred(new() {
                        [$"{nameof(files)}[{i}]"] = [
                            $"File format {fileFormat.MediaType} is not allowed.",
                        ],
                    });
                }

                results[i] = new(Guid.NewGuid(), fileFormat, fileName);
            }
        } finally {
            foreach (var file in files) {
                file.Stream.Seek(0, SeekOrigin.Begin);
            }
        }

        try {
            List<Task<Result>> tasks = [
                ..files.Select((file, index) => blobStorage.Upload(
                    GetAttachmentKey(results[index].Id), 
                    file.Stream, 
                    results[index].Format?.MediaType ?? "application/octet-stream", 
                    cancellationToken
                )),
            ];

            Result[] uploadResults = await Task.WhenAll(tasks);

            if (uploadResults.Any(r => !r.IsSuccess)) {
                await RollbackUploadedFiles();
                return Errors.OperationFailure("upload message attachments");
            }

            return Result<AttachmentUploadResult[]>.Success(results);
        } catch (Exception e) {
            logger.LogError(e, "Exception thrown while uploading attachments for message.");
            
            await RollbackUploadedFiles();
            return Errors.UnexpectedError();
        }

        async Task RollbackUploadedFiles() {
            var deleteResult = await blobStorage.DeleteRange(
                results.Select(r => GetAttachmentKey(r.Id)), 
                CancellationToken.None
            );

            if (!deleteResult.IsSuccess) {
                logger.LogCritical("Unable to compensate the message attachment upload failure: Unable to delete files.");
            }
        }
    }

    public async Task<Result> DeleteAttachments(IReadOnlyCollection<Guid> attachmentIds, CancellationToken cancellationToken = default) {
        return await blobStorage.DeleteRange(attachmentIds.Select(GetAttachmentKey), cancellationToken);
    }

    public string GetPreSignedUrl(Guid attachmentId, TimeSpan expireIn) {
        return blobStorage.GeneratePreSignedUrl(GetAttachmentKey(attachmentId), expireIn);
    }

    public string GetDownloadPreSignedUrl(Guid attachmentId, string? fileName, TimeSpan expireIn) {
        return blobStorage.GenerateDownloadPreSignedUrl(GetAttachmentKey(attachmentId), fileName, expireIn);
    }

    public Task<bool> HasAttachment(Guid attachmentId, CancellationToken cancellationToken = default) {
        return blobStorage.Exists(GetAttachmentKey(attachmentId), cancellationToken);
    }
    
    private static string GetAttachmentKey(Guid attachmentId) {
        return $"attachments/{attachmentId}";
    }
}