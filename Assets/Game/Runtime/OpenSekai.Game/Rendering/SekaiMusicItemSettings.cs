using System.Collections.Generic;

namespace Sekai.Rendering
{
	public static class SekaiMusicItemSettings
	{
		private static readonly List<ISekaiMusicItem> _currentTransparentMusicItems = new List<ISekaiMusicItem>();

		public static bool ExistTransparentMusicItem()
		{
			return _currentTransparentMusicItems.Count > 0;
		}
	}
}
