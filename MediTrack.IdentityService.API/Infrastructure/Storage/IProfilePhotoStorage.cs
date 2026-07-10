namespace MediTrack.IdentityService.API.Infrastructure.Storage;

public interface IProfilePhotoStorage
{
    Task<string> SaveAsync(Stream fileStream, string fileExtension, CancellationToken cancellationToken = default);

    Stream? OpenRead(string fileName);

    string GetContentType(string fileName);

    void Delete(string fileName);
}
