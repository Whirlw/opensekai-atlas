using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.U2D;
using CriWare;

namespace Sekai
{
	public class UIUtility
	{
		private static readonly Dictionary<string, Dictionary<string, Sprite>> _cachedSprites = new Dictionary<string, Dictionary<string, Sprite>>();

		public static Sprite GetSharedSprite(SpriteAtlas atlas, string spriteName)
		{
			if (atlas == null || string.IsNullOrEmpty(spriteName))
			{
				return null;
			}

			string atlasName = atlas.name;
			if (!_cachedSprites.TryGetValue(atlasName, out Dictionary<string, Sprite> atlasSprites))
			{
				atlasSprites = new Dictionary<string, Sprite>();
				_cachedSprites.Add(atlasName, atlasSprites);
			}

			if (atlasSprites.TryGetValue(spriteName, out Sprite cachedSprite) && cachedSprite != null)
			{
				return cachedSprite;
			}

			Sprite sprite = atlas.GetSprite(spriteName);
			if (sprite != null && !atlasSprites.ContainsKey(spriteName))
			{
				atlasSprites.Add(spriteName, sprite);
			}
			return sprite;
		}

		public static void UnloadSharedSprites()
		{
			foreach (Dictionary<string, Sprite> atlasSprites in _cachedSprites.Values)
			{
				UnloadSprites(atlasSprites);
				atlasSprites.Clear();
			}
			_cachedSprites.Clear();
		}

		public static void UnloadSharedSprites(string atlasName)
		{
			if (string.IsNullOrEmpty(atlasName) || !_cachedSprites.TryGetValue(atlasName, out Dictionary<string, Sprite> atlasSprites))
			{
				return;
			}

			UnloadSprites(atlasSprites);
			atlasSprites.Clear();
		}

		private static void UnloadSprites(Dictionary<string, Sprite> sprites)
		{
			foreach (Sprite sprite in sprites.Values)
			{
				if (sprite != null)
				{
					Resources.UnloadAsset(sprite);
				}
			}
		}
	}
}
