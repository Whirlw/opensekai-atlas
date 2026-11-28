using Sekai.Live;
using UnityEngine;

namespace Sekai
{
	public class FlickNoteView : BaseNoteView
	{
		private const float SCROLL_COUNT = 2f;

		[UnityEngine.Serialization.FormerlySerializedAs("_defaultArrowSprites")]
		[SerializeField]
		[UnityEngine.Serialization.FormerlySerializedAs("defaultArrowSprites")]
		private Sprite[] defaultArrowSprites;

		[UnityEngine.Serialization.FormerlySerializedAs("_slanArrowSprites")]
		[SerializeField]
		[UnityEngine.Serialization.FormerlySerializedAs("slanArrowSprites")]
		private Sprite[] slanArrowSprites;

		[UnityEngine.Serialization.FormerlySerializedAs("_defaultArrow")]
		[SerializeField]
		[UnityEngine.Serialization.FormerlySerializedAs("defaultArrow")]
		private SpriteRenderer defaultArrow;

		[UnityEngine.Serialization.FormerlySerializedAs("_slanArrow")]
		[SerializeField]
		[UnityEngine.Serialization.FormerlySerializedAs("slanArrow")]
		private SpriteRenderer slanArrow;

		[UnityEngine.Serialization.FormerlySerializedAs("_defaultMoveRoot")]
		[SerializeField]
		[UnityEngine.Serialization.FormerlySerializedAs("defaultMoveRoot")]
		private Transform defaultMoveRoot;

		[UnityEngine.Serialization.FormerlySerializedAs("_slanMoveRoot")]
		[SerializeField]
		[UnityEngine.Serialization.FormerlySerializedAs("slanMoveRoot")]
		private Transform slanMoveRoot;

		[UnityEngine.Serialization.FormerlySerializedAs("_slanRoot")]
		[SerializeField]
		[UnityEngine.Serialization.FormerlySerializedAs("slanRoot")]
		private Transform slanRoot;

		private SpriteRenderer _currentArrow;

		private Transform _currentMoveRoot;
		private float _downFlipOffset;
		protected override SpriteRenderer DownArrowForSkin => note?.Direction >= NoteDirection.Down ? _currentArrow : null;

		public override void Spawn(INote note, float posZ)
		{
			base.Spawn(note, posZ);

			int widthIndex = note is NoteBase { IsNextRush: true }
				? Mathf.RoundToInt(note.LaneEndF - note.LaneStartF + 1f) - 1
				: note.LaneEnd - note.LaneStart;
			bool down = note.Direction >= NoteDirection.Down;
			bool diagonal = note.Direction is not (NoteDirection.Default or NoteDirection.Down);
			// The diagonal artwork already leans left. Down markers travel in note space,
			// so display their selected artwork on the unrotated renderer.
			bool useSlan = diagonal && !down;
			bool showArrow = note is not NoteBase { IsNextRushConnectorHeadVisual: true };
			SetArrow(defaultArrow, down && diagonal ? slanArrowSprites : defaultArrowSprites, widthIndex, showArrow && !useSlan);
			SetArrow(slanArrow, slanArrowSprites, widthIndex, showArrow && useSlan);
			if (defaultArrow != null)
			{
				defaultArrow.flipX = note.Direction == NoteDirection.DownRight;
				defaultArrow.flipY = down;
				// Reflect the sprite within its own rectangle, even with a bottom pivot.
				_downFlipOffset = down && defaultArrow.sprite != null
					? (defaultArrow.sprite.rect.height - 2f * defaultArrow.sprite.pivot.y) / defaultArrow.sprite.pixelsPerUnit : 0f;
			}

			_currentArrow = useSlan ? slanArrow : defaultArrow;
			_currentMoveRoot = useSlan ? slanMoveRoot : defaultMoveRoot;

			if (slanRoot != null && useSlan)
			{
				bool rotateFromLeft = note.Direction == NoteDirection.Left;
				slanRoot.localScale = rotateFromLeft ? LiveUtility.Vector3One : LiveUtility.Vector3OneMinusX;
				slanRoot.localEulerAngles = rotateFromLeft ? LiveUtility.FlickLeftEulerAngles : LiveUtility.FlickRightEulerAngles;
			}
		}

		public override void Move(float musicTime)
		{
			base.Move(musicTime);
			UpdateFlickArrow(musicTime);
		}

		protected void UpdateFlickArrow(float musicTime)
		{
			if (note == null || _currentMoveRoot == null || _currentArrow == null)
			{
				return;
			}

			float t = Mathf.Repeat(musicTime * SCROLL_COUNT, 1f);
			bool down = note.Direction >= NoteDirection.Down;
			if (down || note is NoteBase { IsNextRush: true })
			{
				float distance = down ? 1f - t : t;
				float horizontal = note.Direction switch
				{
					NoteDirection.Left or NoteDirection.DownRight => -1f,
					NoteDirection.Right or NoteDirection.DownLeft => 1f,
					_ => 0f
				};
				var offset = new Vector3(horizontal, 2f, 0f) * distance;
				if (_currentArrow.flipY) offset.y += _downFlipOffset;
				_currentMoveRoot.localPosition = _currentMoveRoot == slanMoveRoot && slanRoot != null
					? Vector3.Scale(Quaternion.Inverse(slanRoot.localRotation) * offset, slanRoot.localScale)
					: offset;
				_currentArrow.color = new Color(1f, 1f, 1f, 1f - t * t * t);
				return;
			}

			float y = t * 2f;
			_currentMoveRoot.localPosition = Vector3.up * y;
			float alphaT = Mathf.Clamp01(y - 1f);
			_currentArrow.color = Color.Lerp(ColorUtility.WHITE_ALPHA_1, ColorUtility.WHITE_ALPHA_0, alphaT);
		}

		public FlickNoteView()
		{
		}

		private static void SetArrow(SpriteRenderer renderer, Sprite[] sprites, int index, bool visible)
		{
			if (renderer == null)
			{
				return;
			}

			renderer.transform.localScale = visible ? Vector3.one : Vector3.zero;
			if (sprites != null && sprites.Length > 0)
			{
				renderer.sprite = sprites[Mathf.Clamp(index, 0, sprites.Length - 1)];
			}
		}
	}
}
