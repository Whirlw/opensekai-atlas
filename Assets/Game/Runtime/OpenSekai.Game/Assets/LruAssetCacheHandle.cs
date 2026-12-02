using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using Cysharp.Threading.Tasks;

namespace Sekai
{
	public readonly struct LruAssetCacheHandle<TAsset> : IDisposable
	{
		private class InternalHandle : IUniTaskSource<Result>, IUniTaskSource
		{
			private readonly List<(Action<object> continuation, object state)> _continuations;

			private Action<LruAssetCacheLoadingState, TAsset> _cachedUniTaskSubscriptionDelegate;

			public short Version
			{
				[CompilerGenerated]
				get
				{
					throw null;
				}
				[CompilerGenerated]
				private set
				{
					throw null;
				}
			}

			public ILruAssetCacheElement<TAsset> Element
			{
				[CompilerGenerated]
				get
				{
					throw null;
				}
				[CompilerGenerated]
				set
				{
					throw null;
				}
			}

			public LruAssetCacheLoadingState State
			{
				get
				{
					throw null;
				}
			}

			public void Dispose()
			{
				throw null;
			}

			public UniTaskStatus GetStatus(short token)
			{
				throw null;
			}

			public void OnCompleted(Action<object> continuation, object state, short token)
			{
				throw null;
			}

			Result IUniTaskSource<Result>.GetResult(short token)
			{
				throw null;
			}

			void IUniTaskSource.GetResult(short token)
			{
				throw null;
			}

			public UniTaskStatus UnsafeGetStatus()
			{
				throw null;
			}

			public InternalHandle()
			{
			}

			static InternalHandle()
			{
				}
		}

		public struct Result : IEquatable<Result>
		{
			public TAsset loadedObjectWhenSucceeded;

			public bool isError;

			public Result(TAsset loadedObjectWhenSucceeded, bool isError)
			{
				throw null;
			}

			public bool Equals(Result other)
			{
				throw null;
			}

			public override bool Equals(object obj)
			{
				throw null;
			}

			public override int GetHashCode()
			{
				throw null;
			}
		}

		private readonly short _version;

		public LruAssetCacheLoadingState State
		{
			get
			{
				throw null;
			}
		}

		public LruAssetCacheHandle(ILruAssetCacheElement<TAsset> element)
		{
			throw null;
		}

		public bool IsValid()
		{
			throw null;
		}

		public void Dispose()
		{
			throw null;
		}
	}
}
