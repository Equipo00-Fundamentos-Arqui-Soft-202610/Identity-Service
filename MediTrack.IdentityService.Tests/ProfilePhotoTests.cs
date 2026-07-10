using System.Security.Claims;
using System.Text;
using MediTrack.IdentityService.API.Controllers;
using MediTrack.IdentityService.API.Domain.Model;
using MediTrack.IdentityService.API.Infrastructure.Persistence.EFC.Configuration;
using MediTrack.IdentityService.API.Infrastructure.Persistence.EFC.Repositories;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace MediTrack.IdentityService.Tests;

/// Cubre el endpoint de foto de perfil agregado a ProfileController: el
/// usuario se resuelve siempre desde el JWT (nunca desde un id del cliente),
/// se valida formato/tamaño, y se reemplaza/borra el archivo anterior.
public class ProfilePhotoTests
{
    private static IdentityDbContext NewContext() =>
        new(new DbContextOptionsBuilder<IdentityDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options);

    private static ProfileController BuildController(IdentityDbContext context, FakeProfilePhotoStorage storage, int userId)
    {
        var controller = new ProfileController(new UserRepository(context), storage)
        {
            ControllerContext = new ControllerContext
            {
                HttpContext = new DefaultHttpContext
                {
                    User = new ClaimsPrincipal(new ClaimsIdentity(
                        new[] { new Claim("sub", userId.ToString()) }, "TestAuth"))
                }
            }
        };
        return controller;
    }

    private static FormFile BuildPhoto(string contentType, string fileName, int sizeBytes = 10)
    {
        var bytes = Encoding.UTF8.GetBytes(new string('a', sizeBytes));
        var stream = new MemoryStream(bytes);
        return new FormFile(stream, 0, stream.Length, "photo", fileName)
        {
            Headers = new HeaderDictionary(),
            ContentType = contentType,
        };
    }

    [Fact]
    public async Task UploadPhoto_ConImagenValida_GuardaYActualizaProfilePhotoUrl()
    {
        await using var context = NewContext();
        context.Users.Add(new User { Id = 1, Nombre = "Ana", Email = "ana@test.com", Rol = "paciente" });
        await context.SaveChangesAsync();

        var storage = new FakeProfilePhotoStorage();
        var controller = BuildController(context, storage, userId: 1);

        var result = await controller.UploadPhoto(BuildPhoto("image/jpeg", "foto.jpg"));

        Assert.IsType<OkObjectResult>(result);
        var user = await context.Users.FindAsync(1);
        Assert.NotNull(user!.ProfilePhotoUrl);
        Assert.Single(storage.Files);
        Assert.EndsWith(".jpg", user.ProfilePhotoUrl);
    }

    [Fact]
    public async Task UploadPhoto_Reemplazo_BorraElArchivoAnterior()
    {
        await using var context = NewContext();
        context.Users.Add(new User { Id = 2, Nombre = "Luis", Email = "luis@test.com", Rol = "paciente" });
        await context.SaveChangesAsync();

        var storage = new FakeProfilePhotoStorage();
        var controller = BuildController(context, storage, userId: 2);

        await controller.UploadPhoto(BuildPhoto("image/png", "primera.png"));
        var firstFileName = (await context.Users.FindAsync(2))!.ProfilePhotoUrl!;

        await controller.UploadPhoto(BuildPhoto("image/jpeg", "segunda.jpg"));
        var secondFileName = (await context.Users.FindAsync(2))!.ProfilePhotoUrl!;

        Assert.NotEqual(firstFileName, secondFileName);
        Assert.Contains(firstFileName, storage.DeletedFileNames);
        Assert.Single(storage.Files);
    }

    [Theory]
    [InlineData("application/pdf", "documento.pdf")]
    [InlineData("image/jpeg", "sin_extension")]
    public async Task UploadPhoto_ConFormatoNoPermitido_DevuelveBadRequestYNoGuardaNada(string contentType, string fileName)
    {
        await using var context = NewContext();
        context.Users.Add(new User { Id = 3, Nombre = "Eva", Email = "eva@test.com", Rol = "paciente" });
        await context.SaveChangesAsync();

        var storage = new FakeProfilePhotoStorage();
        var controller = BuildController(context, storage, userId: 3);

        var result = await controller.UploadPhoto(BuildPhoto(contentType, fileName));

        Assert.IsType<BadRequestObjectResult>(result);
        Assert.Empty(storage.Files);
        Assert.Null((await context.Users.FindAsync(3))!.ProfilePhotoUrl);
    }

    [Fact]
    public async Task UploadPhoto_ExcedeTamanoMaximo_DevuelveBadRequest()
    {
        await using var context = NewContext();
        context.Users.Add(new User { Id = 4, Nombre = "Rob", Email = "rob@test.com", Rol = "paciente" });
        await context.SaveChangesAsync();

        var storage = new FakeProfilePhotoStorage();
        var controller = BuildController(context, storage, userId: 4);

        var oversized = BuildPhoto("image/jpeg", "grande.jpg", sizeBytes: 6 * 1024 * 1024);

        var result = await controller.UploadPhoto(oversized);

        Assert.IsType<BadRequestObjectResult>(result);
        Assert.Empty(storage.Files);
    }

    [Fact]
    public async Task DeletePhoto_ConFotoExistente_LaBorraYLimpiaProfilePhotoUrl()
    {
        await using var context = NewContext();
        context.Users.Add(new User { Id = 5, Nombre = "Mia", Email = "mia@test.com", Rol = "paciente" });
        await context.SaveChangesAsync();

        var storage = new FakeProfilePhotoStorage();
        var controller = BuildController(context, storage, userId: 5);

        await controller.UploadPhoto(BuildPhoto("image/jpeg", "foto.jpg"));
        await controller.DeletePhoto();

        var user = await context.Users.FindAsync(5);
        Assert.Null(user!.ProfilePhotoUrl);
        Assert.Empty(storage.Files);
    }

    [Fact]
    public async Task GetPhoto_SinFotoGuardada_DevuelveNotFound()
    {
        await using var context = NewContext();
        context.Users.Add(new User { Id = 6, Nombre = "Tom", Email = "tom@test.com", Rol = "paciente" });
        await context.SaveChangesAsync();

        var controller = BuildController(context, new FakeProfilePhotoStorage(), userId: 6);

        var result = await controller.GetPhoto();

        Assert.IsType<NotFoundResult>(result);
    }

    [Fact]
    public async Task GetPhoto_ConFotoGuardada_DevuelveElArchivoConSuContentType()
    {
        await using var context = NewContext();
        context.Users.Add(new User { Id = 7, Nombre = "Zoe", Email = "zoe@test.com", Rol = "paciente" });
        await context.SaveChangesAsync();

        var storage = new FakeProfilePhotoStorage();
        var controller = BuildController(context, storage, userId: 7);

        await controller.UploadPhoto(BuildPhoto("image/png", "foto.png"));

        var result = await controller.GetPhoto();

        var fileResult = Assert.IsType<FileStreamResult>(result);
        Assert.Equal("image/png", fileResult.ContentType);
    }
}
