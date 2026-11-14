using System.Collections.Generic;
using Newtonsoft.Json.Linq;

namespace Tarinoi.Expressions
{
    /// <summary>
    /// Entity field references: <c>Ent.{template}.{group}.{entity}.{field path}</c>
    /// ("Writing your own integration" §5.7).
    /// </summary>
    /// <remarks>
    /// The field path spells the stored entity document — <c>payload.data.rank</c>,
    /// <c>payload.label</c> — except that a dictionary field, stored as a list of
    /// <c>{ key, value }</c> entries, names an entry by its key:
    /// <c>payload.data.stats.strong.score</c>. Only scalars are reachable: a plain string,
    /// number or boolean template field, a list-reference field (which reads as its
    /// option's value), and the built-ins.
    /// </remarks>
    public static class EntityFields
    {
        /// <summary>Segments in a reference to the entity itself: <c>Ent.template.group.entity</c>.</summary>
        public const int EntitySegments = 4;

        static readonly Dictionary<string, string> Builtins = new Dictionary<string, string>
        {
            ["identifier"] = "string",
            ["payload.label"] = "string",
            ["payload.description"] = "string",
            ["payload.is_player_character"] = "boolean",
        };

        static readonly HashSet<string> Scalars = new HashSet<string> { "string", "number", "boolean" };

        /// <summary>What a field path reads as, or why it reads as nothing.</summary>
        public readonly struct FieldType
        {
            /// <summary>The field's type, or null when <see cref="Issue"/> is set.</summary>
            public readonly string DataType;

            /// <summary>The field holds a list reference, which reads as its option's value.</summary>
            public readonly bool ListRef;

            /// <summary>"unknown field" or "unsupported field", or null.</summary>
            public readonly string Issue;

            public FieldType(string dataType, bool listRef, string issue)
            {
                DataType = dataType;
                ListRef = listRef;
                Issue = issue;
            }
        }

        /// <summary>
        /// What a field path reads as on entities of a template. <paramref name="template"/>
        /// is the entity template's payload.
        /// </summary>
        public static FieldType Type(JObject template, IReadOnlyList<string> field)
        {
            var joined = string.Join(".", field);
            if (Builtins.TryGetValue(joined, out var builtin))
            {
                return new FieldType(builtin, false, null);
            }

            if (field.Count <= 2 || field[0] != "payload" || field[1] != "data")
            {
                return Issue("unknown field");
            }

            var props = template?["props"] as JArray;
            for (var i = 2; i < field.Count; i++)
            {
                var prop = FindProp(props, field[i]);
                if (prop == null)
                {
                    return Issue("unknown field");
                }

                var dataType = (string)prop["data_type"];
                if (dataType == "dictionary")
                {
                    // The next segment names an entry by its key, the one after it a
                    // property of the entry.
                    if (i + 2 >= field.Count)
                    {
                        return Issue("unsupported field");
                    }

                    props = prop["props"] as JArray;
                    i++;
                    continue;
                }

                if (i != field.Count - 1)
                {
                    return Issue(dataType != null && Scalars.Contains(dataType) ? "unknown field" : "unsupported field");
                }

                var subType = prop["sub_type"]?.Type == JTokenType.String ? (string)prop["sub_type"] : null;
                var refType = prop["ref_data_type"]?.Type == JTokenType.String ? (string)prop["ref_data_type"] : null;
                if (subType == "list-reference" && !string.IsNullOrEmpty(refType))
                {
                    return new FieldType(refType, true, null);
                }

                if (string.IsNullOrEmpty(subType) && dataType != null && Scalars.Contains(dataType))
                {
                    return new FieldType(dataType, false, null);
                }

                return Issue("unsupported field");
            }

            return Issue("unsupported field");
        }

        /// <summary>
        /// Reads a field from an entity document (<c>{ identifier, payload }</c>). Returns
        /// false, with the reason, when the path names nothing on this entity — a
        /// dictionary key it does not have, say.
        /// </summary>
        public static bool TryRead(JObject entity, IReadOnlyList<string> field, out JToken value, out string error)
        {
            JToken current = entity;
            for (var i = 0; i < field.Count; i++)
            {
                if (current is JArray entries)
                {
                    // A dictionary: name the entry by its key.
                    JToken found = null;
                    foreach (var entry in entries)
                    {
                        if (entry is JObject o && o["key"]?.Type == JTokenType.String && (string)o["key"] == field[i])
                        {
                            found = o["value"];
                            break;
                        }
                    }

                    if (found == null)
                    {
                        value = null;
                        error = $"no entry {field[i]}";
                        return false;
                    }

                    current = found;
                    continue;
                }

                if (!(current is JObject obj) || !obj.TryGetValue(field[i], out var next))
                {
                    value = null;
                    error = "no field " + string.Join(".", Slice(field, i + 1));
                    return false;
                }

                current = next;
            }

            value = current;
            error = null;
            return true;
        }

        static FieldType Issue(string issue) => new FieldType(null, false, issue);

        static JObject FindProp(JArray props, string name)
        {
            if (props == null)
            {
                return null;
            }

            foreach (var prop in props)
            {
                if (prop is JObject o && o["name"]?.Type == JTokenType.String && (string)o["name"] == name)
                {
                    return o;
                }
            }

            return null;
        }

        static IEnumerable<string> Slice(IReadOnlyList<string> list, int count)
        {
            for (var i = 0; i < count; i++)
            {
                yield return list[i];
            }
        }
    }
}
