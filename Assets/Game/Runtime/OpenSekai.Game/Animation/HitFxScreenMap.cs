using System;
using UnityEngine;

namespace Sekai
{
	/// <summary>
	/// A projective map of the screen applied to a hit effect after the camera draws it, so an effect laid out for the
	/// default stage lands where a dynamic stage put its hit (OpenSekai.NextSekai.SonolusHitGeometry). Two maps: one
	/// for the parts lying on the stage (horizontal billboards), one for the parts standing up from it. Each is a 3×3
	/// matrix by rows over normalised device coordinates with y up, taking (x, y, 1) to (x', y', w').
	/// </summary>
	internal readonly struct HitFxScreenMap : IEquatable<HitFxScreenMap>
	{
		internal static readonly HitFxScreenMap Identity = new HitFxScreenMap(
			new Vector4(1f, 0f, 0f, 0f), new Vector4(0f, 1f, 0f, 0f), new Vector4(0f, 0f, 1f, 0f),
			new Vector4(1f, 0f, 0f, 0f), new Vector4(0f, 1f, 0f, 0f), new Vector4(0f, 0f, 1f, 0f));

		internal HitFxScreenMap(Vector4 flatX, Vector4 flatY, Vector4 flatW, Vector4 standingX, Vector4 standingY, Vector4 standingW)
		{
			FlatX = flatX;
			FlatY = flatY;
			FlatW = flatW;
			StandingX = standingX;
			StandingY = standingY;
			StandingW = standingW;
		}

		internal Vector4 FlatX { get; }
		internal Vector4 FlatY { get; }
		internal Vector4 FlatW { get; }
		internal Vector4 StandingX { get; }
		internal Vector4 StandingY { get; }
		internal Vector4 StandingW { get; }

		public bool Equals(HitFxScreenMap other) =>
			FlatX == other.FlatX && FlatY == other.FlatY && FlatW == other.FlatW
			&& StandingX == other.StandingX && StandingY == other.StandingY && StandingW == other.StandingW;

		public override bool Equals(object obj) => obj is HitFxScreenMap other && Equals(other);

		public override int GetHashCode() => HashCode.Combine(FlatX, FlatY, FlatW, StandingX, StandingY, StandingW);
	}
}
