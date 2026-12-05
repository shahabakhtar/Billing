# Attachment storage

How Suite360 stores uploaded files today, which entities use that storage, and what a tenant-based folder layout would break.

This is analysis only. No application code was changed for this document. The project `README.md` is unchanged.

## 1. Current architecture

One pipeline writes every live attachment.

`FileService` always calls `FileStorageFactory.GetService(StorageType.LocalStorage)`, which returns `FileStreamStorageService`. `AzureBlobStorageService` exists and is not constructed. The factory's Azure branch is null.

The upload root comes from `FileStorage:UploadPath`. When that value is blank, the root is `IWebHostEnvironment.WebRootPath` (`wwwroot`).

| Environment | Upload root | Source |
|---|---|---|
| Local | `{WebApi}/wwwroot` | empty `FileStorage:UploadPath` |
| Staging | `/var/lib/suite360-staging/uploads` | `appsettings.Staging.json` and `FILESTORAGE__UPLOADPATH` |
| Production | `/var/lib/suite360/uploads` | `api.env` `FILESTORAGE__UPLOADPATH` |

Startup copies that root into `LocalFileStoragePaths.UploadRoot` and creates two directories:

- `{UploadRoot}/UploadedFiles` — every live upload
- `{UploadRoot}/Uploads` — created at startup. Only the unused `FileRepository.SaveFile(IFormFile)` would write here

There is no `UseStaticFiles`. Files are not public URLs. Preview endpoints read the file and return base64.

`BlobFile` is table `Files`. `Path` is relative, for example `UploadedFiles/{fileName}`. `TenantId` is stored on the row. It is not part of the folder. `IsPublic` does not change the folder. It only enables a low-quality JPEG preview.

### File names

| Upload | Disk name | Value stored in `Files.Path` |
|---|---|---|
| `IFormFile` | `{Guid}_{originalFileName}` | `UploadedFiles/{Guid}_{originalFileName}` |
| Base64 | `file_{Guid}.{extension}` | `UploadedFiles/file_{Guid}.{extension}` |

Examples:

- Local: `{WebApi}/wwwroot/UploadedFiles/3f1c2a..._invoice.pdf`
- Production: `/var/lib/suite360/uploads/UploadedFiles/3f1c2a..._invoice.pdf`
- Database: `UploadedFiles/3f1c2a..._invoice.pdf`

All tenants and all entity types share `UploadedFiles`. No per-entity subdirectory is created. Original names are not sanitized.

`FileStreamStorageService` rejects files larger than 10 MB. Ticket validation allows 25 MB, so a ticket file between those sizes fails in the storage service.

These are not attachment storage:

- CSV imports are parsed in memory.
- `ApplicationLogService` uses `{ContentRoot}/Logs`.
- `IntegrationsController.DownloadZkTecoWindowsAgent` serves `wwwroot/zkteco-windows-agent/Suite360ZkTecoAgent.exe`.
- Project favicons are data URIs on `Project` (`ProjectFaviconHelper`).
- `EmailRequest.Attachments` is never assigned. Nothing writes `EmailFile`.

## 2. Entity map

| Entity | Id | Link | Upload | Save | Retrieve | Delete |
|---|---|---|---|---|---|---|
| Board ticket | `BoardTicket.Id` | `BoardTicketAttachments.FileId` | `POST /api/tickets/attachments/upload/{ticketId}` and `POST /api/tickets` | `BoardTicketAttachmentService.Upload` → `SaveFiles(files, false)` | `GET /api/tickets/attachments/{id}/preview` | `DELETE /api/tickets/attachments/{id}` deletes the link, then the file. Deleting the ticket cascades the link only. The `Files` row and disk file can remain. |
| Comment | `Comment.EntityId` + `EntityType` string | `CommentAttachments.FileId` | `POST /api/comments` | `CommentService.Create` → `SaveFiles(files, false)` | `GET /api/comments/{id}/attachments/{fileId}/preview` | Attachment delete removes the file. Comment delete is a soft delete and leaves files. UI types in use: `Leave`, `Evaluation`, `Reimbursement`. |
| Employee document | `EmployeeDocument.Id` | `EmployeeDocumentFiles.FileId` | `POST /api/employee-documents` and `POST /api/employee-documents/{id}/files/batch` | `EmployeeService.SaveEmployeeDocuments` / `UploadEmployeeDocumentFiles` → `SaveFiles(files, true)` | `GET /api/employee-documents/{id}/files/{fileId}/preview` | `DELETE /api/employee-documents/files/{id}` receives the `BlobFile` id. The join row cascades. |
| Employee picture | `Employee.Id` | `Employees.ProfilePictureId` | `PUT /api/employees/{id}/picture` | `EmployeeService.UpdateProfilePicture` → `SaveFile(file, true)` | `GET /api/employees/{id}/picture` | `DELETE /api/employees/picture/{id}` |
| User picture | `User.Id` | `Users.DisplayPictureId` | `PUT /api/profile/picture` | `UserService.UpdateUserProfilePicture` → `SaveFile(file, true)` | base64 `Preview` / `Avatar` | Replace deletes the previous file. User and employee share one `BlobFile`. |
| Reimbursement receipt | `Reimbursement.Id` | `ReimbursementReceipts.FileId` | `POST` and `PUT /api/reimbursements` | `ReimbursementService.Create` / `Update` | `GET /api/reimbursements/{id}/receipts/{fileId}/preview` | Removed receipts call `DeleteFile`. Cancel cascades receipt rows and leaves the `Files` row (`Restrict`). |
| Payment receipt | `Reimbursement.Id` | `Reimbursements.PaymentReceiptFileId` | `POST /api/reimbursements/{id}/workflow` | `ProcessWorkflow` → `SaveFile(file, true)` | `GET /api/reimbursements/{id}/payment-receipt/{fileId}/preview` | No delete method. FK is `Restrict`. |
| Job resume | `JobApplication.Id` | `JobApplications.ResumeId` | `POST /api/JobApplications/{jobId}` (anonymous, base64) | `JobApplicationService.SubmitApplication` | `GET /api/jobs/{jobId}/applications/{applicationId}/resume` | No delete. FK is `SetNull`. |
| Job custom field | field value, not a file FK | `JobApplicationFieldValues.Value` stores the file id as text | same public submit | `SaveFile`, then `blob.TenantId = job.TenantId` | no preview endpoint | no delete |

`AssetFiles` and `ProjectDocuments` have `BlobFile` foreign keys. No service writes them. `EmailFiles.FullPath` has no writer.

The UI does not build a URL from `Files.Path`. It calls the preview APIs. `Path` is still returned on `BlobFileDTO`.

## 3. Tenant handling

`TenantResolver` reads claim `CustomClaimTypes.TenantId`. `AppDbContext.SetTenant` stamps `TenantId` on insert when it is `Guid.Empty` and the claim is present. That happens at `SaveChanges`, after the bytes are already on disk. `FileStreamStorageService` never receives the tenant.

`Files` has no global query filter. Link tables do (`BoardTicketAttachment`, `CommentAttachment`, `ReimbursementReceipt`, `AssetFile`, `JobApplication`). `GET /api/Files/preview/{id}` loads a file by id with no tenant check.

Public job apply has no tenant claim. `SetTenant` does not stamp the resume. Custom-field files are corrected after insert. Disk layout has no tenant folder in any environment.

## 4. Flows

### Board ticket

1. `BoardTicketAttachmentsController.Upload` reads the form.
2. `BoardTicketAttachmentService.Upload` checks board access and limits.
3. `FileService.SaveIFromFileToFileSystem` names the file `{guid}_{originalName}`.
4. `FileStreamStorageService.UploadIFormFile` writes `{UploadRoot}/UploadedFiles/{fileName}` and sets `Path = UploadedFiles/{fileName}`.
5. `FileRepository.SaveFile` inserts `Files`. `SetTenant` sets `TenantId`.
6. A `BoardTicketAttachments` row stores `FileId`.
7. Preview joins `{UploadRoot}` and `Files.Path`, then returns base64.
8. Delete removes the attachment row, then deletes the disk file and the `Files` row.

`POST /api/tickets` uses the same `Upload` after the ticket is created.

### Employee document

1. `EmployeeDocumentsController.SaveDocument` reads the form.
2. `EmployeeService.SaveEmployeeDocuments` calls `SaveFiles(files, isPublic: true)`.
3. The disk path and `Files` insert are the same as tickets. `IsPublic` only turns on the JPEG thumbnail.
4. `EmployeeDocumentFiles` points at those ids.
5. Preview checks that the document owns `fileId`, then calls `GetPreviewFile`.
6. Single-file delete sends `BlobFile.Id`. Cascade removes `EmployeeDocumentFiles`.

Profile pictures use the same writer, then `GetLowQualityBase64Image` fills `Employee.Avatar` and `User.Avatar`. Later avatar display does not read disk. `AvatarSeeder` does, on startup, when `Avatar` is null.

## 5. Risks

- Preview, delete, and avatar generation all resolve `{UploadRoot} + Files.Path`. Moving a file without updating `Path`, or updating `Path` first, breaks those reads.
- Existing files stay in `UploadedFiles` until a migration moves them.
- API routes use ids. Folder changes do not change those routes.
- Production uploads already live outside `wwwroot` and outside the API directory that deploy replaces. A new tree under `wwwroot` is wiped on deploy. See `markdowns/deployements/DEPLOYMENT.md`.
- Cached `Avatar` values survive a move. Null avatars do not, until the file is readable.
- One `BlobFile` is shared by `User.DisplayPictureId` and `Employee.ProfilePictureId`. An entity folder cannot have two owners.
- Comment type is a free string. Job custom-field files are a guid stored as text. A migration that follows foreign keys only will miss them.
- Ticket delete, comment soft-delete, and reimbursement cancel can leave `Files` rows and disk files. Migrate from `Files`, not only from live parents.
- `Files` has no tenant filter.
- Public resumes may have `TenantId` empty. That is inferred from save order, not from production data.
- Original file names are unsanitized. `Path.Combine` can leave `UploadedFiles` if the name contains `..` or a slash.
- Production file counts and historical `Uploads/` rows were not inspected.

## 6. Recommended layout

`{TenantId}/{EntityType}/{EntityId}/{FileName}` does not match this model. `FileService.SaveFile` does not know the entity. Profile pictures have two owners. Comments use a string type. Job form files have no file foreign key.

Keep the dedicated upload root. Do not add the new tree under `wwwroot`.

New files:

```text
{UploadRoot}/attachments/{TenantId}/{BlobFileId}/{sanitizedFileName}
```

Example:

```text
/var/lib/suite360/uploads/attachments/8c2e.../3f1c.../invoice.pdf
```

Stored path:

```text
attachments/8c2e.../3f1c.../invoice.pdf
```

Pass the tenant into the storage service. For a public resume, set `job.TenantId` before the write. Retrieval must keep using `Files.Path`. Do not rebuild the path from the entity.

## 7. Backward-compatible migration

`Resolve`, `GetFilePreview`, and `DeleteFile` already join the root and the stored relative path. Old and new layouts work together while old rows keep `UploadedFiles/...`.

1. Change only the two upload methods to write the new relative path.
2. Keep reading `UploadedFiles` and `Uploads`.
3. Migrate from `Files`. Skip rows whose `Path` already starts with `attachments/`. Copy, read the copy back, update `Files.Path`, then delete the old file. A failed read leaves the old path.
4. Do not change API routes or the preview payload.
5. Rollback is "stop writing the new prefix." Migrated rows still resolve. Keep the old file until the new read succeeds.
6. Empty `TenantId`: leave the file in `UploadedFiles`, or use `attachments/unscoped/{BlobFileId}/`. Do not invent a tenant.
7. Profile pictures are one `Files` row. Do not copy them twice.
8. Orphan `Files` rows still get a folder. They have an id and usually a tenant.
9. Sanitize the stored name. Keep the original name in `Title` and `Name`.

### Methods to change for new writes

- `FileStreamStorageService.UploadIFormFile`
- `FileStreamStorageService.UploadFromBase64`
- `FileService.SaveIFromFileToFileSystem`
- `FileService.SaveBase64FileToFileSystem`
- `JobApplicationService.SubmitApplication` (resume tenant before write)
- `Program.cs` directory creation

Leave preview, delete, controllers, `BlobFile.GetLowQualityBase64Image`, `BlobFileExtensions`, `AvatarSeeder`, and the frontend preview services unchanged unless a row's `Path` is updated.

`FileRepository.SaveFile(IFormFile)` is unused. Change it only if that writer is kept.

## 8. Source

### `src/Core/Domain/Common/LocalFileStoragePaths.cs`

```csharp
namespace Suite360.Core.Domain.Common;

public static class LocalFileStoragePaths
{
    public static string UploadRoot { get; set; } =
        Path.Combine(Directory.GetCurrentDirectory(), "wwwroot");

    public static string Resolve(string relativePath)
    {
        if (string.IsNullOrWhiteSpace(relativePath))
            return UploadRoot;

        return Path.Combine(UploadRoot, relativePath.TrimStart('/', '\\'));
    }
}
```

### `src/Application/Abstractions/Interfaces/Helpers/IAppConfiguration.cs`

```csharp
namespace Suite360.Application.Abstractions.Interfaces.Helpers
{
    public interface IAppConfiguration
    {
        string WebRootPath { get; }
        string UploadRootPath { get; }
        string TimelinksBaseUrl { get; }
    }
}
```

### `src/WebApi/Helpers/AppConfiguration.cs`

```csharp
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Suite360.Application.Abstractions.Interfaces.Helpers;

namespace Suite360.Infrastructure.Helpers
{
    public class AppConfiguration : IAppConfiguration
    {
        private const string DefaultTimelinksBaseUrl = "https://app.timelinks.io";

        public string WebRootPath { get; }
        public string UploadRootPath { get; }
        public string TimelinksBaseUrl { get; }

        public AppConfiguration(IWebHostEnvironment env, IConfiguration configuration)
        {
            WebRootPath = env.WebRootPath;
            var configured = configuration["FileStorage:UploadPath"]?.Trim();
            UploadRootPath = string.IsNullOrWhiteSpace(configured) ? env.WebRootPath : configured;

            var configuredTimelinksBaseUrl = configuration["Timelinks:BaseUrl"]?.Trim().TrimEnd('/');
            TimelinksBaseUrl = string.IsNullOrWhiteSpace(configuredTimelinksBaseUrl) ? DefaultTimelinksBaseUrl : configuredTimelinksBaseUrl;
        }
    }
}
```

### `src/WebApi/appsettings.Staging.json`

```json
{
    "FileStorage": {
        "UploadPath": "/var/lib/suite360-staging/uploads"
    }
}
```

`src/WebApi/example.appsettings.json` has no `FileStorage` section. It does contain an `AzureBlobStorage` section. That file also contains secrets, so it is not copied here.

### `src/WebApi/Program.cs` (startup only)

```csharp
var appConfiguration = app.Services.GetRequiredService<IAppConfiguration>();
LocalFileStoragePaths.UploadRoot = appConfiguration.UploadRootPath;
Directory.CreateDirectory(Path.Combine(appConfiguration.UploadRootPath, "UploadedFiles"));
Directory.CreateDirectory(Path.Combine(appConfiguration.UploadRootPath, "Uploads"));
```

`Program.cs` does not call `UseStaticFiles`. Later it calls `app.SeedAvatarBackfill()`.

### `src/Application/Services/Abstractions/IFileStorageService.cs`

```csharp
public interface IFileStorageService
{
    Task<BlobFile> UploadIFormFile(IFormFile file, string fileName = null, bool isPublic = false, int maxFileSize = 10 * 1024 * 1024);
    Task<BlobFile> UploadFromBase64(Base64File file, string fileName = null, bool isPublic = false, int maxFileSize = 10 * 1024 * 1024);
    Task<FilePreviewResultDTO> GetFilePreview(string path);
    Task<bool> DeleteFile(string filePath);
    Task<bool> FileExists(string filePath);
}
```

### `src/Application/Services/FileStorageFactory.cs`

```csharp
public class FileStorageFactory
{
    private readonly FileStreamStorageService _local;
    private readonly AzureBlobStorageService _azure;

    public FileStorageFactory(FileStreamStorageService local)
    {
        _local = local;
        //_azure = azure;
    }

    public IFileStorageService GetService(StorageType type)
    {
        return type switch
        {
            StorageType.LocalStorage => _local,
            StorageType.Azure => _azure,
            _ => throw new NotSupportedException("Storage type not supported")
        };
    }
}
```

### `src/Application/Services/FileStreamStorageService.cs`

```csharp
public class FileStreamStorageService : IFileStorageService
{
    private readonly string _uploadRootPath;
    private readonly int DefaultMaxFileSize = 10 * 1024 * 1024; //10 MB

    public FileStreamStorageService(IAppConfiguration appConfiguration)
    {
        _uploadRootPath = appConfiguration.UploadRootPath;
    }

    public async Task<BlobFile> UploadFromBase64(Base64File file, string fileName = null, bool isPublic = false, int maxFileSize = 10 * 1024 * 1024)
    {
        if(file.Base64FileString.Length > maxFileSize)
        {
            throw new ModelValidationException($"File size exceeds the maximum allowed size of {maxFileSize} bytes");
        }
        byte[] fileBytes = Convert.FromBase64String(file.Base64FileString);
        string uploadsFolderPath = Path.Combine(_uploadRootPath, "UploadedFiles");
        if (!Directory.Exists(uploadsFolderPath))
        {
            Directory.CreateDirectory(uploadsFolderPath);
        }
        string filePath = Path.Combine(uploadsFolderPath, fileName);
        File.WriteAllBytes(filePath, fileBytes);
        return await Task.FromResult(new BlobFile
        {
            Path = $"UploadedFiles/{fileName}",
            Name = fileName,
            Extension = file.Extension,
            IsPublic = isPublic,
            Title = file.Name
        });
    }

    public async Task<BlobFile> UploadIFormFile(IFormFile file, string fileName = null, bool isPublic = false, int maxFileSize = 10 * 1024 * 1024)
    {
        if(file.Length > maxFileSize)
        {
            throw new ModelValidationException($"File size exceeds the maximum allowed size of {maxFileSize} bytes");
        }
        string uploadsFolderPath = Path.Combine(_uploadRootPath, "UploadedFiles");
        if (!Directory.Exists(uploadsFolderPath))
        {
            Directory.CreateDirectory(uploadsFolderPath);
        }
        string filePath = Path.Combine(uploadsFolderPath, fileName);
        string extension = Path.GetExtension(fileName).Replace(".", "");
        string fileTitle = file.FileName;
        using (var fileStream = new FileStream(filePath, FileMode.Create))
        {
            file.CopyTo(fileStream);
        }

        return await Task.FromResult(new BlobFile
        {
            Path = $"UploadedFiles/{fileName}",
            Name = fileName,
            Extension = extension,
            IsPublic = isPublic,
            Title = fileTitle
        });
    }

    public async Task<FilePreviewResultDTO> GetFilePreview(string path)
    {
        var fullPath = Path.Combine(_uploadRootPath, path);

        if (!File.Exists(fullPath))
            throw new FileNotFoundException("File not found", fullPath);

        var bytes = await File.ReadAllBytesAsync(fullPath);

        return new FilePreviewResultDTO
        {
            Base64 = Convert.ToBase64String(bytes),
            Extension = Path.GetExtension(fullPath)?.Trim('.').ToLower(),
            MimeType = GetMimeType(fullPath),
            FileName = Path.GetFileName(fullPath)
        };
    }

    private string GetMimeType(string filePath)
    {
        var ext = Path.GetExtension(filePath).ToLower();

        return ext switch
        {
            ".jpg" or ".jpeg" => "image/jpeg",
            ".png" => "image/png",
            ".gif" => "image/gif",
            ".webp" => "image/webp",
            ".bmp" => "image/bmp",
            ".svg" => "image/svg+xml",
            ".pdf" => "application/pdf",
            ".doc" => "application/msword",
            ".docx" => "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
            ".xls" => "application/vnd.ms-excel",
            ".xlsx" => "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            ".txt" => "text/plain",
            ".md" => "text/markdown",
            ".zip" => "application/zip",
            _ => "application/octet-stream"
        };
    }

    public async Task<bool> DeleteFile(string filePath)
    {
        try
        {
            string fullPath = Path.Combine(_uploadRootPath, filePath);
            if (System.IO.File.Exists(fullPath))
            {
                System.IO.File.Delete(fullPath);
                return true;
            }
            else
            {
                Console.WriteLine($"File not found: {fullPath}");
                return false;
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Error deleting file: {ex.Message}");
            return false;
        }
    }

    public Task<bool> FileExists(string filePath)
    {
        string fullPath = Path.Combine(_uploadRootPath, filePath);
        return Task.FromResult(System.IO.File.Exists(fullPath));
    }
}
```

### `src/Application/Services/FileService.cs`

```csharp
public class FileService
{
    private readonly   IFileRepository _fileRepository;
    protected readonly IFileStorageService _fileStorageService;
    protected readonly string webRootPath;
    public FileService(IFileRepository fileRepository , FileStorageFactory factory, IAppConfiguration appConfiguration)
    {
        _fileRepository = fileRepository;
        _fileStorageService = factory.GetService(StorageType.LocalStorage);
        webRootPath = appConfiguration.WebRootPath;
    }

    public async Task<BlobFile> GetFile(Guid id)
    {
        var file = await _fileRepository.GetFile(id);
        return file;
    }

    public async Task DeleteFile(Guid id)
    {
        var file = await GetFile(id);
        await _fileStorageService.DeleteFile(file.Path);
        await _fileRepository.Delete(id);
    }

    public async Task DeleteFiles(List<Guid> id)
    {
        var files = await _fileRepository.GetQueryable().Where(f => id.Contains(f.Id)).ToListAsync();
        foreach (var file in files)
        {
            await _fileStorageService.DeleteFile(file.Path);
        }
        await _fileRepository.DeleteMuliple(files);
    }

    public async Task<BlobFile> SaveFile(Base64File file, bool isPublic = false)
    {
        var savedfile = await SaveBase64FileToFileSystem(file, isPublic);
        var dbSavedFile = await _fileRepository.SaveFile(savedfile);
        return dbSavedFile;
    }

    public async Task<BlobFile> SaveFile(IFormFile file, bool isPublic = false)
    {
        var savedfile = await SaveIFromFileToFileSystem(file, isPublic);
        var dbSavedFile = await _fileRepository.SaveFile(savedfile);
        return dbSavedFile;
    }

    public async Task<List<BlobFile>> SaveFiles(List<Base64File> files, bool isPublic = false)
    {
        var savedFiles = new List<BlobFile>();
        foreach (var file in files)
        {
            var _file = await SaveFile(file, isPublic);
            savedFiles.Add(_file);
        }
        return savedFiles;
    }

    public async Task<List<BlobFile>> SaveFiles(List<IFormFile> files, bool isPublic = false)
    {
        var savedFiles = new List<BlobFile>();
        foreach (var file in files)
        {
            var _file = await SaveFile(file, isPublic);
            savedFiles.Add(_file);
        }
        return savedFiles;
    }

    public async Task<FilePreviewResultDTO> GetPreviewFile(Guid id)
    {
        var file = await GetFile(id);
        var dto = await _fileStorageService.GetFilePreview(file.Path);
        dto.Title = file.Title ?? file.Name;
        return dto;
    }

    private async Task<BlobFile> SaveBase64FileToFileSystem(Base64File file, bool isPublic = false)
    {
        string fileName = $"file_{Guid.NewGuid()}.{file.Extension}";
        var blobfile = await _fileStorageService.UploadFromBase64(file, fileName, isPublic);
        return blobfile;
    }

    private async Task<BlobFile> SaveIFromFileToFileSystem(IFormFile file, bool isPublic = false)
    {
        string fileName = $"{Guid.NewGuid()}_{file.FileName}";
        var blobfile = await _fileStorageService.UploadIFormFile(file, fileName, isPublic);
        return blobfile;
    }
}
```

`webRootPath` is assigned and never used.

### `src/Application/Abstractions/Interfaces/IFileRepository.cs`

```csharp
public interface IFileRepository : IGenericRepository<BlobFile>
{
    Task<BlobFile> SaveFile(BlobFile file);
    Task<BlobFile> GetFile(Guid id);
    Task DeleteFile(Guid id);
    Task<BlobFile> SaveFile(IFormFile file, bool isPublic = false);
}
```

### `src/Infrastructure/Persistence/Repositories/FileRepository.cs`

`GetFile`, `DeleteFile`, and `SaveFile(BlobFile)` are normal `Files` table operations. The live path uses `SaveFile(BlobFile)` only.

`SaveFile(IFormFile)` is unused by `FileService`. It writes a different folder:

```csharp
public async Task<BlobFile> SaveFile(IFormFile file, bool isPublic = false)
{
    if (file == null || file.Length == 0)
        return null;

    string uploadsFolder = Path.Combine(_uploadRootPath, "Uploads");
    if (!Directory.Exists(uploadsFolder))
        Directory.CreateDirectory(uploadsFolder);

    string storedFileName = $"{Guid.NewGuid()}_{file.FileName}";
    string filePath = Path.Combine(uploadsFolder, storedFileName);

    string extension = Path.GetExtension(file.FileName).TrimStart('.');

    using (var stream = new FileStream(filePath, FileMode.Create))
    {
        await file.CopyToAsync(stream);
    }

    return new BlobFile
    {
        Path = $"Uploads/{storedFileName}",
        Name = storedFileName,
        Extension = extension,
        IsPublic = isPublic
    };
}
```

### `src/Core/Domain/Entities/AppFile.cs`

`BlobFile` implements `ITenant` and stores `Id`, `TenantId`, `Path`, `Name`, `Title`, `Extension`, `IsPublic`, and `StorageType`.

`Preview` calls `GetLowQualityBase64Image()` only when `IsPublic` is true. That method loads `{UploadRoot}/{Path}` through `LocalFileStoragePaths.Resolve`, resizes to 200×200, and encodes JPEG at quality 30. SVG is excluded. `GetFileString` reads the same resolved path and returns base64.

```csharp
public enum StorageType
{
    LocalStorage,
    Azure,
    S3
}
```

Local uploads never set `StorageType`, so it stays `LocalStorage` (0).

### `src/Application/DTO/File/FilePreviewResultDTO.cs`

```csharp
public class FilePreviewResultDTO
{
    public string Base64 { get; set; }
    public string Extension { get; set; }
    public string MimeType { get; set; }
    public string FileName { get; set; }
    public string Title { get; set; }
}
```

### `src/Application/DTO/File/BlobFileDTO.cs`

```csharp
public class BlobFileDTO
{
    public Guid Id { get; set; }
    public string Path { get; set; }
    public string Title { get; set; }
    public string Name { get; set; }
    public string Extension { get; set; }
    public bool IsPublic { get; set; }
    public StorageType StorageType { get; set; }
    public string Preview { get; set; }

    public BlobFileDTO(BlobFile model, int previewSize = 80)
    {
        Id = model.Id;
        Path = model.Path;
        Name = model.Name;
        Extension = model.Extension;
        IsPublic = model.IsPublic;
        StorageType = model.StorageType;
        Preview = model.Preview ?? model.GetLowQualityBase64Image(previewSize, previewSize);
        Title = model.Title ?? model.Name;
    }
}
```

### `src/Application/DTO/Extentions/BlobFileExtensions.cs`

`ToDTO` generates a JPEG preview only when `IsPublic`, the extension is an image, and `StorageType == LocalStorage`. `GeneratePreview` and `GetFileString` both call `LocalFileStoragePaths.Resolve`.

```csharp
private static string GeneratePreview(string relativePath, int width, int height)
{
    var fullPath = LocalFileStoragePaths.Resolve(relativePath);
    if (!File.Exists(fullPath)) return null;

    using var image = Image.Load(fullPath);
    image.Mutate(x => x.Resize(new ResizeOptions { Size = new Size(width, height), Mode = ResizeMode.Max }));

    using var ms = new MemoryStream();
    image.SaveAsJpeg(ms, new SixLabors.ImageSharp.Formats.Jpeg.JpegEncoder { Quality = 30 });
    return Convert.ToBase64String(ms.ToArray());
}
```

### `src/WebApi/Controllers/FilesController.cs`

```csharp
[ApiController]
[Route("api/[controller]")]
public class FilesController : BaseController
{
    [HttpGet("preview/{Id}")]
    public async Task<IActionResult> GetFilePreview(Guid Id)
    {
        var dto = await _fileService.GetPreviewFile(Id);
        return ApiResponse(dto);
    }
}
```

Route: `GET /api/Files/preview/{id}`. No tenant check on the `Files` row.

### Tenant stamp

`src/Infrastructure/Security/TenantResolver.cs`:

```csharp
public static CurrentTenant GetCurrentTenant(this IHttpContextAccessor httpContext)
{
    try
    {
        if (httpContext.HttpContext == null)
        {
            return null;
        }
        string? id = httpContext.HttpContext.User.FindFirstValue(CustomClaimTypes.TenantId);
        Guid.TryParse(id, out Guid tId);
        return new CurrentTenant(tId);
    }
    catch
    {
        return null;
    }
}
```

`CurrentTenant.IsSet` is true when the id is not `Guid.Empty`.

`AppDbContext.SetTenant`:

```csharp
public void SetTenant()
{
    var entries = ChangeTracker.Entries()
        .Where(e => e.State == EntityState.Added && e.Entity.GetType()
        .GetProperty("TenantId")?.PropertyType == typeof(Guid));

    foreach (var entry in entries)
    {
        var idProperty = entry.Entity.GetType().GetProperty("TenantId");
        if (idProperty != null)
        {
            var currentValue = (Guid)idProperty.GetValue(entry.Entity);
            if (currentValue == Guid.Empty && Tenant.IsSet)
            {
                idProperty.SetValue(entry.Entity, Tenant.Id);
            }
        }
    }
}
```

`SaveChanges` and `SaveChangesAsync` call `SetTenant()` before the base save. There is no `modelBuilder.Entity<BlobFile>` query filter.

### `src/WebApi/Controllers/Tickets/BoardTicketAttachmentsController.cs`

| Method | Route |
|---|---|
| `ListByTicket` | `GET api/tickets/attachments/by-ticket/{ticketId}` |
| `GetById` | `GET api/tickets/attachments/{id}` |
| `Preview` | `GET api/tickets/attachments/{id}/preview` |
| `Create` | `POST api/tickets/attachments` with an existing `FileId` |
| `Upload` | `POST api/tickets/attachments/upload/{ticketId}` |
| `Delete` | `DELETE api/tickets/attachments/{id}` |

```csharp
[HttpPost("upload/{ticketId:guid}"), RequiredPermissions(Permissions.BOARDS_READ)]
public async Task<ActionResult> Upload(Guid ticketId)
{
    var form = await Request.ReadFormAsync();
    var files = form.Files.ToList();
    var attachments = await _attachmentService.Upload(ticketId, files);
    return ApiResponse(attachments);
}
```

### `BoardTicketAttachmentService` file methods

`Upload` calls `_fileService.SaveFiles(files, false)`, then inserts `BoardTicketAttachment` with `FileId = blob.Id`.

```csharp
public async Task Delete(Guid id)
{
    // ... load attachment, check board access ...
    var fileId = attachment.FileId;
    await _attachmentRepository.Delete(attachment);
    await _fileService.DeleteFile(fileId);
}

public async Task<FilePreviewResultDTO> Preview(Guid id)
{
    // ... load attachment, check board access ...
    return await _fileService.GetPreviewFile(attachment.FileId);
}
```

`ValidateFiles` allows 10 files and 25 MB each. The storage service still enforces 10 MB.

`BoardTicketService.Create` calls `_attachmentService.Upload(ticket.Id, files)` after the ticket is saved.

### `src/WebApi/Controllers/CommentsController.cs`

`POST /api/comments` deserializes form field `comment` and passes `form.Files` to `CommentService.Create`.

`GET /api/comments/{id}/attachments/{fileId}/preview` calls `PreviewAttachment`.

`DELETE /api/comments/{id}/attachments/{attachmentId}` calls `DeleteAttachment`.

`CommentService.Create` calls `_fileService.SaveFiles(files, false)` and builds `CommentAttachment` rows. Limit is 5 files, 10 MB each.

```csharp
if (files != null && files.Count > 0)
{
    var blobs = await _fileService.SaveFiles(files, false);
    attachments = blobs.Select(f => new CommentAttachment { FileId = f.Id }).ToList();
}
```

`PreviewAttachment` checks the comment owns `fileId`, then `GetPreviewFile`.

`DeleteAttachment` calls `DeleteFile` and then deletes the join row.

`Delete` sets `IsDeleted = true` and does not touch files.

### Employee documents and pictures

`EmployeeDocumentsController`:

| Method | Route |
|---|---|
| `SaveDocument` | `POST /api/employee-documents` |
| `UploadMultipleFiles` | `POST /api/employee-documents/{id}/files/batch` |
| `PreviewDocument` | `GET /api/employee-documents/{id}/files/{fileId}/preview` |
| `DeleteDocumentFile` | `DELETE /api/employee-documents/files/{id}` |
| `DeleteEmployeeDocument` | `DELETE /api/employee-documents/{id}` |

`SaveEmployeeDocuments` calls `SaveFiles(files, true)` and attaches `EmployeeDocumentFile` rows.

`UploadEmployeeDocumentFiles` saves files, inserts join rows, and deletes the new blobs if the database insert fails.

`DeleteDocumentFile(Guid id)` calls `_fileService.DeleteFile(id)`. The UI sends `f.file.id`, the `BlobFile` id (`web/src/views/employees/EmployeeDocuments/EmployeeDocumentModal.vue`). `EmployeeDocumentFile.FileId` is `OnDelete(Cascade)`.

`UpdateProfilePicture` saves with `isPublic: true`, copies the thumbnail into `Employee.Avatar` and `User.Avatar`, points both pictures at the same blob, then deletes the previous file ids.

`GetEmployeePicture` calls `GetPreviewFile(employee.ProfilePicture.Id)`.

`EmployeesController`: `GET /api/employees/{id}/picture`, `PUT /api/employees/{id}/picture`, `DELETE /api/employees/picture/{id}`.

`ProfileController.UpdateMyProfilePicture`: `PUT /api/profile/picture` → `UserService.UpdateUserProfilePicture`, which mirrors the employee picture flow.

### Reimbursements

`ReimbursementsController.Create` and `Update` pass form files to `ReimbursementService`.

`Create` calls `SaveFiles(files, true)` and builds `ReimbursementReceipt` rows.

`Update` deletes removed receipts with `DeleteFile`, then saves new files the same way.

`ProcessWorkflow`, action `MarkAsPaid`, calls `SaveFile(paymentReceiptFile, true)` and sets `PaymentReceiptFile`.

Preview routes:

- `GET /api/reimbursements/{id}/receipts/{fileId}/preview`
- `GET /api/reimbursements/{id}/payment-receipt/{fileId}/preview`

`Cancel` deletes the reimbursement. Receipt rows cascade. `ReimbursementReceipt.FileId` is `Restrict`, so the `Files` row and disk file remain.

### Job applications

`JobApplicationsController` is `[AllowAnonymous]`.

`POST /api/JobApplications/{jobId}` → `JobApplicationService.SubmitApplication`.

Custom file fields:

```csharp
var blob = await _fileService.SaveFile(row.File, isPublic: false);
blob.TenantId = job.TenantId;
await _unitOfWork.FileRepository.Update(blob);
fileValueByFieldId[row.CustomFieldId] = blob.Id.ToString();
```

Resume:

```csharp
var resumeBlob = await _fileService.SaveFile(dto.Resume, isPublic: false);
resumeId = resumeBlob.Id;
```

The resume tenant is not set from `job.TenantId`. The application row itself sets `TenantId = job.TenantId`.

`GET /api/jobs/{jobId}/applications/{applicationId}/resume` calls `GetPreviewFile(application.ResumeId)`.

### Avatar backfill

`src/WebApi/Seeders/AvatarSeeder.cs` runs from `Program.cs`. For employees and users with a picture and a null `Avatar`, it calls `BlobFile.GetLowQualityBase64Image()`, which reads `Files.Path` from disk.

```csharp
private static string ComputeAvatar(BlobFile picture)
{
    try
    {
        return picture.GetLowQualityBase64Image() ?? string.Empty;
    }
    catch
    {
        return string.Empty;
    }
}
```

### Azure (not on the live path)

`AzureBlobStorageService.UploadIFormFile` and `UploadFromBase64` upload to the configured container and set `StorageType = Azure`. `FileStorageFactory` does not receive this service. Do not design the folder move around Azure unless the factory is wired.

### Frontend preview calls

| File | Call |
|---|---|
| `web/src/services/FileService.js` | `GET /api/Files/preview/{id}` |
| `web/src/services/Board/TicketAttachmentService.js` | `GET /api/tickets/attachments/{id}/preview` |
| `web/src/services/EmployeeDocumentService.js` | `GET /api/employee-documents/{id}/files/{fileId}/preview` |
| `web/src/services/CommentService.js` | `GET /api/comments/{id}/attachments/{fileId}/preview` |
| `web/src/services/ReimbursementService.js` | receipt and payment-receipt preview routes |

`DocumentPreviewModal.vue` renders `data:{mime};base64,{base64}`. It does not request `Files.Path` as a URL.
