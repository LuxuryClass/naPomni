using System.Text.Json;
using System.Text.Json.Serialization;
using Reminders.Core.Utils;

namespace Reminders.Api.Infrastructure;

internal sealed class MemberRoleJsonConverter : JsonConverter<MemberRole>
{
    public override MemberRole Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType != JsonTokenType.String)
            throw new JsonException();

        var value = reader.GetString();
        if (string.Equals(value, nameof(MemberRole.Member), StringComparison.OrdinalIgnoreCase))
            return MemberRole.Member;

        if (string.Equals(value, nameof(MemberRole.Admin), StringComparison.OrdinalIgnoreCase))
            return MemberRole.Admin;

        throw new JsonException();
    }

    public override void Write(Utf8JsonWriter writer, MemberRole value, JsonSerializerOptions options)
    {
        writer.WriteStringValue(Enum.GetName(value) ?? throw new JsonException());
    }
}
