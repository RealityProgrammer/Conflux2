using Conflux.Domain;
using Conflux.IntegrationTests.Infrastructure;
using Conflux.WebApi.Dto;

namespace Conflux.IntegrationTests.Features.User.UpdateProfile;

public abstract class TestsBase : IntegrationTestsBase {
    protected static void AddMediaUpdateContent(
        MultipartFormDataContent formContent,
        Optional<Stream?> avatar,
        Optional<Stream?> banner
    ) {
        if (avatar.HasValue) {
            if (avatar.Value is { } stream) {
                formContent.Add(new StringContent(nameof(FileOperationType.Set)), "Avatar.Type");
                formContent.Add(new StreamContent(stream), "Avatar.File", "avatar.png");
            } else {
                formContent.Add(new StringContent(nameof(FileOperationType.Delete)), "Avatar.Type");
            }
        } else {
            formContent.Add(new StringContent(nameof(FileOperationType.NoMod)), "Avatar.Type");
        }

        if (banner.HasValue) {
            if (banner.Value is { } stream) {
                formContent.Add(new StringContent(nameof(FileOperationType.Set)), "Banner.Type");
                formContent.Add(new StreamContent(stream), "Banner.File", "banner.png");
            } else {
                formContent.Add(new StringContent(nameof(FileOperationType.Delete)), "Banner.Type");
            }
        } else {
            formContent.Add(new StringContent(nameof(FileOperationType.NoMod)), "Banner.Type");
        }
    }
}