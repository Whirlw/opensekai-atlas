using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using OpenSekai.Charts;

namespace OpenSekai.NextSekai
{
    /// <summary>One data entry of a level entity: a number, or a reference to another entity by name.</summary>
    public readonly struct SonolusLevelValue
    {
        public string Name { get; }
        public double Value { get; }

        /// <summary>The referenced entity's name, or null for a plain number.</summary>
        public string Reference { get; }

        public SonolusLevelValue(string name, double value, string reference)
        {
            Name = name;
            Value = value;
            Reference = reference;
        }
    }

    public sealed class SonolusLevelEntity
    {
        public string Archetype { get; }

        /// <summary>The name other entities refer to this one by, or null.</summary>
        public string Name { get; }

        public IReadOnlyList<SonolusLevelValue> Data { get; }

        public SonolusLevelEntity(string archetype, string name, IReadOnlyList<SonolusLevelValue> data)
        {
            Archetype = archetype ?? throw new ArgumentNullException(nameof(archetype));
            Name = name;
            Data = data ?? Array.Empty<SonolusLevelValue>();
        }
    }

    /// <summary>A Sonolus level's data: its entities in level order and the background music offset.</summary>
    public sealed class SonolusLevel
    {
        private const string STAGE = "Stage";

        public double BgmOffset { get; }
        public IReadOnlyList<SonolusLevelEntity> Entities { get; }

        public SonolusLevel(double bgmOffset, IReadOnlyList<SonolusLevelEntity> entities)
        {
            BgmOffset = bgmOffset;
            Entities = entities ?? throw new ArgumentNullException(nameof(entities));
        }

        /// <summary>
        /// Whether the level has stages of its own (a <c>Stage</c> entity). Without one the engine draws its default
        /// stage, whatever stage events the level has.
        /// </summary>
        public bool HasStages
        {
            get
            {
                foreach (SonolusLevelEntity entity in Entities)
                {
                    if (entity.Archetype == STAGE) return true;
                }

                return false;
            }
        }

        /// <summary>
        /// The level without the entities the engine does not define and the project ignores (skills, fever, editor
        /// folders). Entities of any other undefined archetype stay, so the runtime still refuses them.
        /// </summary>
        public SonolusLevel PlayableBy(SonolusEngine engine)
        {
            if (engine == null) throw new ArgumentNullException(nameof(engine));
            if (Entities.All(e => engine.ArchetypeId(e.Archetype) >= 0)) return this;
            var kept = Entities.Where(e => engine.ArchetypeId(e.Archetype) >= 0
                || NextRushCompatibility.Classify(e.Archetype) != NextRushEntityStatus.IgnoredByProject).ToList();
            return new SonolusLevel(BgmOffset, kept);
        }

        /// <summary>Reads LevelData JSON, gzip-compressed or not.</summary>
        public static SonolusLevel Load(Stream stream)
        {
            if (stream == null) throw new ArgumentNullException(nameof(stream));
            return Parse(SonolusEngineFile.ReadObject(stream));
        }

        public static SonolusLevel Parse(JObject source)
        {
            var entities = new List<SonolusLevelEntity>();
            if (source["entities"] is JArray items)
            {
                foreach (var item in items)
                {
                    var data = new List<SonolusLevelValue>();
                    if (item["data"] is JArray values)
                    {
                        foreach (var value in values)
                        {
                            string reference = value["ref"]?.Type == JTokenType.String ? (string)value["ref"] : null;
                            double number = reference == null ? value.Value<double?>("value") ?? 0.0 : 0.0;
                            data.Add(new SonolusLevelValue((string)value["name"], number, reference));
                        }
                    }

                    string name = item["name"]?.Type == JTokenType.String ? (string)item["name"] : null;
                    entities.Add(new SonolusLevelEntity((string)item["archetype"], name, data));
                }
            }

            return new SonolusLevel(source.Value<double?>("bgmOffset") ?? 0.0, entities);
        }
    }
}
