using System;
using Sekai.UI;
using UnityEngine;

namespace Sekai
{
	public class UIPartsCharacterIcon : ListViewItem
	{
		public enum Size
		{
			S = 0,
			SM = 1,
			M = 2,
			L = 3,
			WorldMap = 4,
			AreaExp = 5,
			Shop = 6,
			GachaMemberDetail = 7,
			Manual = 8
		}

		public enum ViewMode
		{
			Character = 0,
			Mob = 1,
			Direct = 2
		}

		[UnityEngine.Serialization.FormerlySerializedAs("_iconImage")]
		[SerializeField]
		private CustomImage iconImage;

		[UnityEngine.Serialization.FormerlySerializedAs("_assetBundleIconImage")]
		[SerializeField]
		private CustomImage assetBundleIconImage;

		[UnityEngine.Serialization.FormerlySerializedAs("_characterId")]
		[SerializeField]
		private int characterId;

		[UnityEngine.Serialization.FormerlySerializedAs("_iconSize")]
		[SerializeField]
		private Size iconSize;

		[UnityEngine.Serialization.FormerlySerializedAs("_frameImage")]
		[SerializeField]
		private CustomImage frameImage;

		[UnityEngine.Serialization.FormerlySerializedAs("_grayMaskObj")]
		[SerializeField]
		private GameObject grayMaskObj;

		private ViewMode _viewMode;

		public int CharacterId
		{
			get
			{
				throw null;
			}
			set
			{
				throw null;
			}
		}

		public Size IconSize
		{
			get
			{
				throw null;
			}
			set
			{
				throw null;
			}
		}

		public void Setup(IUIPartsCharacterIconConfiguration configuration)
		{
			throw null;
		}

		[Obsolete("Use Setup(IUIPartsCharacterIconConfiguration configuration)")]
		public void Setup(int _characterId, Size size)
		{
			throw null;
		}

		[Obsolete("Use Setup(IUIPartsCharacterIconConfiguration configuration)")]
		public void Setup(int _characterId, Color color)
		{
			throw null;
		}

		[Obsolete("Use Setup(IUIPartsCharacterIconConfiguration configuration)")]
		public void Setup(int _characterId, Size size, Color color)
		{
			throw null;
		}

		[Obsolete("Use Setup(IUIPartsCharacterIconConfiguration configuration)")]
		public void Setup(int _characterId, Size size, SupportUnitType supportUnitType, UnitType unitType)
		{
			throw null;
		}

		public void Empty()
		{
			throw null;
		}

		public void Mob()
		{
			throw null;
		}

		public void Mob(Size size)
		{
			throw null;
		}

		private void Awake()
		{
			throw null;
		}

		private void Setup(int _characterId)
		{
			throw null;
		}

		private void Setup(Color color)
		{
			throw null;
		}

		private void Setup(Size size)
		{
			throw null;
		}

		public UIPartsCharacterIcon()
		{
			throw null;
		}
	}
}
