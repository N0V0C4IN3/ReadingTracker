// PROTOTYPE — throwaway. Compile-time JSON for the types the Book page reads, so the first read of
// each does not build its converters by reflection in the interpreter. Anything else falls back.
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.Json.Serialization.Metadata;

namespace ReadingTracker.Web.Services;

[JsonSourceGenerationOptions(JsonSerializerDefaults.Web)]
[JsonSerializable(typeof(IReadOnlyList<LibraryEntry>))]
[JsonSerializable(typeof(LibraryEntry))]
[JsonSerializable(typeof(CatalogBook))]
[JsonSerializable(typeof(IReadOnlyList<ReadingSessionView>))]
[JsonSerializable(typeof(IReadOnlyList<QuoteView>))]
public sealed partial class PrototypeJsonContext : JsonSerializerContext
{
    public static readonly JsonSerializerOptions ProbeOptions = new(JsonSerializerDefaults.Web)
    {
        TypeInfoResolver = JsonTypeInfoResolver.Combine(Default, new DefaultJsonTypeInfoResolver()),
    };
}
