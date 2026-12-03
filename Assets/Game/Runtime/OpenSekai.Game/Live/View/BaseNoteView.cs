using Sekai.Live;
using UnityEngine;

namespace Sekai
{
	public abstract class BaseNoteView : MonoBehaviour
	{
		private static readonly int _noteShowRateId = Shader.PropertyToID("_NoteShowRate");

		[SerializeField]
		protected SpriteRenderer spriteRenderer;

		[SerializeField]
		protected Renderer[] noteRenderers;

		protected Vector2 spawnPosition;

		protected Vector2[] judgmentPositions;

		protected INote note;

		protected float posZ;
		private MaterialPropertyBlock _palette;
		private int _style;
		private NoteSkinRenderer[] _skinRenderers;
		protected virtual SpriteRenderer DownArrowForSkin => null;

		internal void PrepareSkin()
		{
			var renderers = GetComponentsInChildren<SpriteRenderer>(true);
			_skinRenderers = System.Array.ConvertAll(renderers, r => new NoteSkinRenderer(r, transform));
		}

		internal void BindSkin(LiveNoteSkin skin)
		{
			var downArrow = DownArrowForSkin;
			foreach (var renderer in _skinRenderers) renderer.Bind(skin, downArrow);
		}

		internal void MoveWithSkin(float time)
		{
			// No restore before the move: Place tells what the move rewrote from what it left placed (X-B7).
			Move(time);
			if (_skinRenderers != null)
				foreach (var renderer in _skinRenderers) renderer.Place();
		}

		protected void ApplyStyle(int style) => NextRushPalette.Apply(noteRenderers, style, ref _style, ref _palette);

		public virtual void Setup(Vector2 spawnPosition, Vector2[] judgmentPositions, float noteShowRate)
		{
			this.spawnPosition = spawnPosition;
			this.judgmentPositions = judgmentPositions;
			if (spriteRenderer == null)
			{
				spriteRenderer = GetComponentInChildren<SpriteRenderer>(true);
			}
			if (noteRenderers == null || noteRenderers.Length == 0)
			{
				noteRenderers = GetComponentsInChildren<Renderer>(true);
			}

			transform.localScale = Vector3.zero;
			ApplyNoteShowRate(noteShowRate);
		}

		public virtual void Move(float musicTime)
		{
			if (note == null)
			{
				return;
			}

			if (!LiveConfig.IsKeyVisible(note, musicTime))
			{
				transform.localScale = Vector3.zero;
				return;
			}

			float progress = LiveConfig.GetNoteViewProgress(LiveConfig.ViewProgressOf(note, musicTime));
			if (note is NoteBase native)
			{
				ApplyStyle(native.NativeStyle);
				if (native.IsNextRushConnectorHeadVisual && spriteRenderer != null)
					spriteRenderer.size = LiveUtility.CalcSpriteRendererSize(note.LaneEndF - note.LaneStartF);
			}
			transform.localPosition = CalcNotePosition(ref progress);
			transform.localScale = Vector3.one * progress;
			UpdateSpritePayload(progress);
		}

		public virtual void Spawn(INote note, float posZ)
		{
			this.note = note;
			this.posZ = posZ;
			ApplyStyle(note is NoteBase native ? native.NativeStyle : 0);
			gameObject.SetActive(true);
			if (spriteRenderer != null)
			{
				float width = note is NoteBase { NativeScroll: not null }
					? note.LaneEndF - note.LaneStartF : note.LaneEnd - note.LaneStart;
				spriteRenderer.size = LiveUtility.CalcSpriteRendererSize(width);
			}
			UpdateSpritePayload(0f);
		}

		public virtual void Unspawn()
		{
			if (_skinRenderers != null)
				foreach (var renderer in _skinRenderers) renderer.Unbind();
			note = null;
			transform.localScale = Vector3.zero;
			gameObject.SetActive(false);
		}

		public virtual void Change(Vector2 vector)
		{
		}

		protected virtual Vector3 CalcNotePosition(ref float progress)
		{
			if (note == null)
			{
				return Vector3.zero;
			}

			Vector2 center = note is NoteBase { NativeScroll: not null }
				? GetLaneCenter(note.LaneStartF, note.LaneEndF) : GetLaneCenter(note.LaneStart, note.LaneEnd);
			Vector2 effectiveSpawnPos = spawnPosition;
			if (note is NoteBase noteBase && noteBase.IsNegativeSpeed)
			{
				// 使用 spawnPosition 关于判定线的对称点作为负流速起点
				// 保证：1.距离完全对称  2.progress=1时精确在center  3.不会往上漂移
				effectiveSpawnPos = 2f * center - spawnPosition;
				// 防止 progress>1 时 LerpUnclamped 导致超出判定线往上漂移
				progress = Mathf.Min(progress, 1f);
			}
			Vector2 position = Vector2.LerpUnclamped(effectiveSpawnPos, center, progress);
			return new Vector3(position.x, position.y, posZ);
		}

		protected BaseNoteView()
		{
		}

		protected Vector2 GetLaneCenter(float laneStart, float laneEnd)
		{
			return note is NoteBase { NativeScroll: not null }
				? LiveConfig.NativeLanePosition((laneStart + laneEnd) * 0.5f)
				: (GetLanePosition(laneStart) + GetLanePosition(laneEnd)) * 0.5f;
		}

		protected Vector2 GetLanePosition(float lane)
		{
			if (judgmentPositions == null || judgmentPositions.Length == 0)
			{
				return Vector2.zero;
			}

			float clamped = Mathf.Clamp(lane, 0f, judgmentPositions.Length - 1);
			int leftIndex = Mathf.Clamp(Mathf.FloorToInt(clamped), 0, judgmentPositions.Length - 1);
			int rightIndex = Mathf.Clamp(Mathf.CeilToInt(clamped), 0, judgmentPositions.Length - 1);
			float t = Mathf.Clamp01(clamped - leftIndex);
			return Vector2.LerpUnclamped(judgmentPositions[leftIndex], judgmentPositions[rightIndex], t);
		}

		protected void UpdateSpritePayload(float progress)
		{
			if (spriteRenderer == null || note == null || judgmentPositions == null || judgmentPositions.Length == 0)
			{
				return;
			}

			Color color = spriteRenderer.color;
			bool native = note is NoteBase { NativeScroll: not null };
			float left = native ? note.LaneStartF : note.LaneStart, right = native ? note.LaneEndF : note.LaneEnd;
			color.r = ((left + right) * 0.5f + 0.5f) / judgmentPositions.Length;
			color.g = (right - left + 0.5f) / judgmentPositions.Length;
			color.b = progress;
			spriteRenderer.color = color;
		}

		protected void ApplyNoteShowRate(float noteShowRate)
		{
			if (noteRenderers == null)
			{
				return;
			}

			foreach (Renderer renderer in noteRenderers)
			{
				if (renderer == null)
				{
					continue;
				}

				Material material = renderer.material;
				if (material != null)
				{
					material.SetFloat(_noteShowRateId, noteShowRate);
				}
			}
		}
	}
}
