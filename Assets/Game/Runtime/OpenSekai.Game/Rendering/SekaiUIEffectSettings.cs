using System.Collections.Generic;

namespace Sekai.Rendering
{
	public static class SekaiUIEffectSettings
	{
		private static List<SekaiUIEffectParameter> _parameters = new List<SekaiUIEffectParameter>();

		public static readonly SekaiUIBlurParameter Blur = new SekaiUIBlurParameter();

		public static IReadOnlyList<SekaiUIEffectParameter> Parameters => _parameters;
	}
}
