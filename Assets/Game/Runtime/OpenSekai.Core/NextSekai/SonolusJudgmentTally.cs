using System;
using OpenSekai.Shared.Scoring;
using Sekai;
using Sekai.Core.Live;

namespace OpenSekai.NextSekai
{
    /// <summary>
    /// Scores a dynamic-stage run by the project's rules from the judgments the engine records. Every level
    /// entity whose archetype takes input is one scored note; when it despawns, its EntityInput judgment
    /// (1 Perfect, 2 Great, 3 Good, 0 Miss) is counted in despawn order, with the same cumulative split of
    /// 1,000,000 the original engine uses (ScoreLogic): note i of n is worth
    /// round(1e6 (i + 1) / n) - round(1e6 i / n) at Perfect, 85 % at Great and 50 % at Good, rounded half to even
    /// in single precision like Mathf.RoundToInt.
    /// </summary>
    public sealed class SonolusJudgmentTally
    {
        public const int JUDGMENT_MISS = 0;
        public const int JUDGMENT_PERFECT = 1;
        public const int JUDGMENT_GREAT = 2;
        public const int JUDGMENT_GOOD = 3;

        private const int MAXIMUM_SCORE = ScoreGauge.MAXIMUM_SCORE;

        private readonly SonolusPlayRuntime _runtime;
        private readonly bool _auto;
        private readonly int[] _pending;
        private int _pendingCount;
        private int _scored;
        private LiveScore _score;

        /// <param name="auto">An autoplay run: its Perfect judgments count as auto, as ScoreLogic counts NoteResult.Auto,
        /// so the result shows them as autoplay and the run earns no clear award.</param>
        public SonolusJudgmentTally(SonolusPlayRuntime runtime, bool auto = false)
        {
            _runtime = runtime ?? throw new ArgumentNullException(nameof(runtime));
            _auto = auto;
            var archetypes = runtime.Engine.Archetypes;
            _pending = new int[runtime.LevelEntityCount];
            for (int e = 0; e < runtime.LevelEntityCount; e++)
            {
                if (archetypes[runtime.ArchetypeOf(e)].HasInput) _pending[_pendingCount++] = e;
            }

            _score.totalComboCount = _pendingCount;
            _score.life = 1000;
            _score.rank = ScoreRank.D;
        }

        public LiveScore Score => _score;

        /// <summary>
        /// Raised for each note as it is counted, in despawn order, with its judgment (<see cref="JUDGMENT_PERFECT"/>
        /// and the rest) and the points it added; <see cref="Score"/> already includes it.
        /// </summary>
        public event Action<int, int> Judged;

        public int NoteCount => _score.totalComboCount;

        /// <summary>Notes not yet judged.</summary>
        public int Remaining => _pendingCount;

        /// <summary>Counts the notes that despawned since the last call. Call after each step; allocates nothing.</summary>
        public void Update()
        {
            int kept = 0;
            for (int i = 0; i < _pendingCount; i++)
            {
                int entity = _pending[i];
                if (_runtime.StateOf(entity) != SonolusPlayRuntime.STATE_DESPAWNED)
                {
                    _pending[kept++] = entity;
                    continue;
                }

                Add((int)_runtime.EntityInput(entity, 0));
            }

            _pendingCount = kept;
        }

        private void Add(int judgment)
        {
            int before = _score.totalScore;
            int baseScore = Cumulative(_scored + 1) - Cumulative(_scored);
            _scored++;
            switch (judgment)
            {
                case JUDGMENT_PERFECT:
                    if (_auto) _score.autoCount++;
                    else _score.perfectCount++;
                    _score.totalScore += baseScore;
                    break;
                case JUDGMENT_GREAT:
                    _score.greatCount++;
                    _score.totalScore += (int)Math.Round(baseScore * 0.85f);
                    break;
                case JUDGMENT_GOOD:
                    _score.goodCount++;
                    _score.totalScore += (int)Math.Round(baseScore * 0.5f);
                    break;
                default:
                    _score.missCount++;
                    break;
            }

            // Perfect and Great keep the combo, as in ScoreLogic.UpdateCombo.
            _score.combo = judgment == JUDGMENT_PERFECT || judgment == JUDGMENT_GREAT ? _score.combo + 1 : 0;
            if (_score.combo > _score.maxCombo) _score.maxCombo = _score.combo;
            _score.rank = ScoreGauge.Standard.RankOf(_score.totalScore);
            RaiseJudged(judgment, _score.totalScore - before);
        }

        private void RaiseJudged(int judgment, int points) => Judged?.Invoke(judgment, points);

        private int Cumulative(int count) =>
            _score.totalComboCount <= 0
                ? 0
                : (int)(((long)MAXIMUM_SCORE * count + _score.totalComboCount / 2) / _score.totalComboCount);
    }
}
