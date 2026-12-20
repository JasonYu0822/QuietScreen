using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace QuietScreen
{
    public sealed class SceneDefinitionJsonConverter
        : JsonConverter<SceneDefinition>
    {
        public override SceneDefinition Read(
            ref Utf8JsonReader reader,
            Type typeToConvert,
            JsonSerializerOptions options)
        {
            using (JsonDocument document = JsonDocument.ParseValue(ref reader))
            {
                JsonElement root = document.RootElement;
                if (root.ValueKind != JsonValueKind.Object)
                {
                    throw new JsonException("场景必须是 JSON 对象。");
                }

                string type = ReadType(root, options);
                bool knownType = SceneLibrary.IsKnownType(type);
                SceneDefinition scene = new SceneDefinition();
                Dictionary<string, JsonElement> extensionData = null;

                foreach (JsonProperty property in root.EnumerateObject())
                {
                    if (Matches(property.Name, "id", options))
                    {
                        scene.Id = ReadString(property.Value, property.Name);
                    }
                    else if (Matches(property.Name, "name", options))
                    {
                        scene.Name = ReadString(property.Value, property.Name);
                    }
                    else if (Matches(property.Name, "type", options))
                    {
                        scene.Type = type;
                    }
                    else if (Matches(property.Name, "createdAt", options))
                    {
                        scene.CreatedAt = ReadString(
                            property.Value,
                            property.Name);
                    }
                    else if (Matches(property.Name, "updatedAt", options))
                    {
                        scene.UpdatedAt = ReadString(
                            property.Value,
                            property.Name);
                    }
                    else if (knownType &&
                        String.Equals(
                            type,
                            SceneTypes.FlipClock,
                            StringComparison.Ordinal) &&
                        Matches(property.Name, "flipClock", options))
                    {
                        scene.FlipClock =
                            JsonSerializer.Deserialize<FlipClockScene>(
                                property.Value.GetRawText(),
                                options);
                    }
                    else if (knownType &&
                        String.Equals(
                            type,
                            SceneTypes.Text,
                            StringComparison.Ordinal) &&
                        Matches(property.Name, "text", options))
                    {
                        scene.Text = JsonSerializer.Deserialize<TextScene>(
                            property.Value.GetRawText(),
                            options);
                    }
                    else
                    {
                        if (extensionData == null)
                        {
                            extensionData =
                                new Dictionary<string, JsonElement>(
                                    StringComparer.Ordinal);
                        }

                        extensionData[property.Name] =
                            property.Value.Clone();
                    }
                }

                if (String.Equals(
                        type,
                        SceneTypes.FlipClock,
                        StringComparison.Ordinal) &&
                    scene.FlipClock == null)
                {
                    throw new JsonException(
                        "flipClock 场景必须包含 flipClock 对象。");
                }

                if (String.Equals(
                        type,
                        SceneTypes.Text,
                        StringComparison.Ordinal) &&
                    scene.Text == null)
                {
                    throw new JsonException(
                        "text 场景必须包含 text 对象。");
                }

                scene.ExtensionData = extensionData;
                return scene;
            }
        }

        public override void Write(
            Utf8JsonWriter writer,
            SceneDefinition value,
            JsonSerializerOptions options)
        {
            writer.WriteStartObject();
            WriteString(writer, "id", value.Id, options);
            WriteString(writer, "name", value.Name, options);
            WriteString(writer, "type", value.Type, options);
            WriteString(writer, "createdAt", value.CreatedAt, options);
            WriteString(writer, "updatedAt", value.UpdatedAt, options);

            if (value.FlipClock != null)
            {
                writer.WritePropertyName("flipClock");
                JsonSerializer.Serialize(
                    writer,
                    value.FlipClock,
                    options);
            }

            if (value.Text != null)
            {
                writer.WritePropertyName("text");
                JsonSerializer.Serialize(writer, value.Text, options);
            }

            if (value.ExtensionData != null)
            {
                foreach (KeyValuePair<string, JsonElement> item
                    in value.ExtensionData)
                {
                    writer.WritePropertyName(item.Key);
                    item.Value.WriteTo(writer);
                }
            }

            writer.WriteEndObject();
        }

        private static string ReadType(
            JsonElement root,
            JsonSerializerOptions options)
        {
            bool found = false;
            string result = null;

            foreach (JsonProperty property in root.EnumerateObject())
            {
                if (Matches(property.Name, "type", options))
                {
                    found = true;
                    result = ReadString(
                        property.Value,
                        property.Name);
                }
            }

            if (!found)
            {
                throw new JsonException("场景缺少 type 字段。");
            }

            if (String.IsNullOrWhiteSpace(result))
            {
                throw new JsonException("场景 type 不能为空。");
            }

            return result;
        }

        private static string ReadString(
            JsonElement value,
            string propertyName)
        {
            if (value.ValueKind == JsonValueKind.String)
            {
                return value.GetString();
            }

            if (value.ValueKind == JsonValueKind.Null)
            {
                return null;
            }

            throw new JsonException(
                "场景字段 " + propertyName + " 必须是字符串。");
        }

        private static bool Matches(
            string actual,
            string expected,
            JsonSerializerOptions options)
        {
            return String.Equals(
                actual,
                expected,
                options.PropertyNameCaseInsensitive
                    ? StringComparison.OrdinalIgnoreCase
                    : StringComparison.Ordinal);
        }

        private static void WriteString(
            Utf8JsonWriter writer,
            string propertyName,
            string value,
            JsonSerializerOptions options)
        {
            if (value == null &&
                options.DefaultIgnoreCondition ==
                    JsonIgnoreCondition.WhenWritingNull)
            {
                return;
            }

            writer.WriteString(propertyName, value);
        }
    }
}
