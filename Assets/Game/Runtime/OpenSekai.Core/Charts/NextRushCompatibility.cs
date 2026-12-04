using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace OpenSekai.Charts
{
    public enum NextRushRevision
    {
        Base = 0,
        Sonolus110 = 1,
        ApparentElevation = 2
    }

    public enum NextRushEntityStatus
    {
        CompilerCandidate,
        IgnoredByProject,
        Unsupported,
        RuntimeOnly,
        Unknown
    }

    public sealed class NextRushCompatibilityReport
    {
        public NextRushRevision? Revision { get; }
        public int InitialLife { get; }
        public IReadOnlyList<(string Archetype, NextRushEntityStatus Status, int Count)> Archetypes { get; }
        public IReadOnlyList<string> UnsupportedFeatures { get; }
        public IReadOnlyList<string> InvalidData { get; }
        public bool PassesPreflight => UnsupportedFeatures.Count == 0 && InvalidData.Count == 0;

        /// <summary>
        /// The chart uses the dynamic stage (Stage, CameraChange and the Stage*Change entities, the ones classified
        /// Unsupported). The original engine cannot play it; the dynamic-stage engine (OpenSekai.NextSekai) can.
        /// </summary>
        public bool HasDynamicStage => Archetypes.Any(a => a.Status == NextRushEntityStatus.Unsupported);

        /// <summary>
        /// A dynamic-stage chart the dynamic-stage engine can load: it runs the upstream engine itself, so the
        /// original engine's feature limits do not apply, but malformed data and unknown entities still do.
        /// </summary>
        public bool IsDynamicStagePlayable => HasDynamicStage && InvalidData.Count == 0
            && Archetypes.All(a => a.Status != NextRushEntityStatus.Unknown);

        internal NextRushCompatibilityReport(NextRushRevision? revision, int initialLife,
            List<(string, NextRushEntityStatus, int)> archetypes, List<string> unsupported, List<string> invalid)
        {
            Revision = revision;
            InitialLife = initialLife;
            Archetypes = archetypes.AsReadOnly();
            UnsupportedFeatures = unsupported.AsReadOnly();
            InvalidData = invalid.AsReadOnly();
        }
    }

    /// <summary>Classifies authored entities against the pinned play-mode input. The compiler validates note fields and graphs.</summary>
    public static class NextRushCompatibility
    {
        private static readonly HashSet<string> _noteKinds = new HashSet<string>(StringComparer.Ordinal)
        {
            "TapNote", "FlickNote", "TraceNote", "TraceFlickNote", "ReleaseNote",
            "HeadTapNote", "HeadFlickNote", "HeadTraceNote", "HeadTraceFlickNote", "HeadReleaseNote",
            "TailTapNote", "TailFlickNote", "TailTraceNote", "TailTraceFlickNote", "TailReleaseNote", "TickNote"
        };

        public static NextRushEntityStatus Classify(string archetype)
        {
            switch (archetype)
            {
                case "Skill": case "FeverChance": case "FeverStart": case "EditorGroupFolder": case "EditorStageFolder":
                    return NextRushEntityStatus.IgnoredByProject;
                case "Initialization": case "#BPM_CHANGE": case "#TIMESCALE_GROUP": case "#TIMESCALE_CHANGE":
                case "Connector": case "SimLine": case "TransientHiddenTickNote": case "AnchorNote": case "DamageNote":
                case "TransientHiddenDamageTickNote":
                case "FakeAnchorNote": case "FakeDamageNote":
                case "FakeTransientHiddenTickNote": case "FakeTransientHiddenDamageTickNote":
                    return NextRushEntityStatus.CompilerCandidate;
                case "Stage": case "CameraChange":
                case "StageTransformChange": case "StageMaskChange": case "StagePivotChange": case "StageStyleChange":
                    return NextRushEntityStatus.Unsupported;
                case "StaticStage": case "_InputManager": case "ParticleManager":
                case "SlideManager": case "ConnectorSfxManager":
                case "SlotGlowEffect": case "SlotEffect": case "ComboJudge": case "JudgmentAccuracy": case "DamageFlash":
                    return NextRushEntityStatus.RuntimeOnly;
            }

            if (archetype == null) return NextRushEntityStatus.Unknown;
            string kind = GetNoteKind(WithoutFakePrefix(archetype));
            if (kind == null || !_noteKinds.Contains(kind)) return NextRushEntityStatus.Unknown;
            return NextRushEntityStatus.CompilerCandidate;
        }

        public static string WithoutFakePrefix(string archetype) =>
            archetype.StartsWith("Fake", StringComparison.Ordinal) ? archetype.Substring(4) : archetype;

        public static string GetNoteKind(string archetype)
        {
            if (archetype.StartsWith("Normal", StringComparison.Ordinal)) return archetype.Substring(6);
            if (archetype.StartsWith("Critical", StringComparison.Ordinal)) return archetype.Substring(8);
            return null;
        }

        public static NextRushCompatibilityReport Analyze(NextRushChart source)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));
            var archetypes = new List<(string, NextRushEntityStatus, int)>();
            var unsupported = new List<string>();
            var invalid = new List<string>();
            if (Math.Abs(source.BgmOffset) > NextRushChart.MAX_ABSOLUTE_TIME_SECONDS)
                invalid.Add("bgmOffset 超出播放时间范围");

            foreach (var group in source.Entities.GroupBy(e => e.Archetype, StringComparer.Ordinal))
            {
                var status = Classify(group.Key);
                archetypes.Add((group.Key, status, group.Count()));
                switch (status)
                {
                    case NextRushEntityStatus.RuntimeOnly:
                        invalid.Add(group.Key + " 是引擎内部实体");
                        break;
                    case NextRushEntityStatus.Unknown:
                        unsupported.Add("未知实体 " + group.Key);
                        break;
                    case NextRushEntityStatus.Unsupported:
                        unsupported.Add(group.Key);
                        break;
                }
            }

            NextRushRevision? revision = null;
            int initialLife = 1000;
            var initializations = source.Entities.Where(e => e.Archetype == "Initialization").Take(2).ToArray();
            if (initializations.Length != 1)
                invalid.Add("需要且只能有一个 Initialization");
            else
                revision = AnalyzeInitialization(source, initializations[0], unsupported, invalid, ref initialLife);

            return new NextRushCompatibilityReport(revision, initialLife, archetypes, unsupported, invalid);
        }

        private static NextRushRevision? AnalyzeInitialization(NextRushChart source, NextRushEntity entity,
            List<string> unsupported, List<string> invalid, ref int initialLife)
        {
            foreach (var field in entity.Fields)
                if (field != "revision" && field != "initialLife" && field != "firstCamera")
                    unsupported.Add("Initialization." + field);

            NextRushRevision? revision = null;
            try
            {
                double value = entity.Number("revision", (int)NextRushRevision.Sonolus110);
                if (value == (int)NextRushRevision.Base || value == (int)NextRushRevision.Sonolus110
                    || value == (int)NextRushRevision.ApparentElevation)
                    revision = (NextRushRevision)(int)value;
                else
                    unsupported.Add(FormattableString.Invariant($"Initialization.revision={value}"));
            }
            catch (InvalidDataException) { invalid.Add("Initialization.revision 需要数值"); }

            try
            {
                double value = entity.Number("initialLife", initialLife);
                if (value < 0 || value > int.MaxValue || value % 1 != 0)
                    invalid.Add("Initialization.initialLife 需要有效的非负整数");
                else
                    initialLife = (int)value;
            }
            catch (InvalidDataException) { invalid.Add("Initialization.initialLife 需要数值"); }

            try
            {
                // Upstream's own levels write "no camera" as the number 0 instead of a reference.
                var camera = IsZero(entity, "firstCamera") ? null : entity.Reference("firstCamera");
                if (camera != null)
                {
                    if (source.NamedEntities.TryGetValue(camera, out var target) && target.Archetype == "CameraChange")
                        unsupported.Add("Initialization.firstCamera");
                    else
                        invalid.Add("Initialization.firstCamera 未指向 CameraChange");
                }
            }
            catch (InvalidDataException) { invalid.Add("Initialization.firstCamera 需要实体引用"); }

            return revision;
        }

        private static bool IsZero(NextRushEntity entity, string field)
        {
            if (!entity.Has(field)) return false;
            try
            {
                return entity.Number(field, double.NaN) == 0;
            }
            catch (InvalidDataException)
            {
                return false;
            }
        }
    }
}
