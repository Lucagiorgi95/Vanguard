using System;
using Game.Core.Grid;
using Newtonsoft.Json;

namespace Game.Core.Data
{
    /// <summary>Reads and writes <see cref="GridCoord"/> as a compact [x, y] array.</summary>
    public sealed class GridCoordJsonConverter : JsonConverter<GridCoord>
    {
        private const int ComponentCount = 2;

        public override GridCoord ReadJson(JsonReader reader, Type objectType, GridCoord existingValue, bool hasExistingValue, JsonSerializer serializer)
        {
            if (reader.TokenType != JsonToken.StartArray)
            {
                throw new JsonSerializationException($"Expected a cell as [x, y] at '{reader.Path}', found {reader.TokenType}.");
            }

            var values = serializer.Deserialize<int[]>(reader);
            if (values == null || values.Length != ComponentCount)
            {
                throw new JsonSerializationException($"A cell must have exactly 2 integers [x, y] at '{reader.Path}'.");
            }

            return new GridCoord(values[0], values[1]);
        }

        public override void WriteJson(JsonWriter writer, GridCoord value, JsonSerializer serializer)
        {
            writer.WriteStartArray();
            writer.WriteValue(value.X);
            writer.WriteValue(value.Y);
            writer.WriteEndArray();
        }
    }
}
