using System.Text.Json;
using System.Text.Json.Serialization;
using ApexPost.Branch.Models;

namespace ApexPost.Branch.Services;

public sealed partial class BranchDirectory : IBranchDirectory
{
    private const string FileName = "branches.json";

    public async Task<IReadOnlyList<BranchOffice>> GetAsync()
    {
        await using var file = await FileSystem.OpenAppPackageFileAsync(FileName);
        return await JsonSerializer.DeserializeAsync(file, BranchJson.Default.ListBranchOffice) ?? [];
    }

    [JsonSourceGenerationOptions(PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase, RespectNullableAnnotations = true, RespectRequiredConstructorParameters = true)]
    [JsonSerializable(typeof(List<BranchOffice>))]
    private sealed partial class BranchJson : JsonSerializerContext;
}
