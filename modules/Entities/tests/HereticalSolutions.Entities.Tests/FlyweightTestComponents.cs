using System;

using System.Collections.Generic;

using System.Text;

using HereticalSolutions.Entities;
using HereticalSolutions.Entities.Flyweight;
using HereticalSolutions.Entities.Universe;

namespace HereticalSolutions.Entities.Tests
{
	public struct FlyweightMovementConfig
	{
		public float Speed;
		public int Footwear;
	}

	public struct FlyweightNamedTag
	{
		public string Name;
	}

	public struct FlyweightNestedConfig
	{
		public FlyweightMovementConfig Movement;
		public int Level;
	}

	public enum FlyweightRarity
	{
		Common,
		Rare
	}

	public struct FlyweightEnumTag
	{
		public FlyweightRarity Rarity;
	}

	public struct FlyweightBagWrapper
	{
		public List<int> Items;
	}

	public struct FlyweightEntityRefHolder
	{
		public EntityRef Target;
	}

	public struct FlyweightUniverseRefHolder
	{
		public UniverseEntityRef Target;
	}

	public struct FlyweightPointerTag
	{
		public IntPtr Handle;
	}

	public sealed class FlyweightEntityRefListPayload
	{
		public List<EntityRef> Items = new List<EntityRef>();
	}

	public sealed class FlyweightEntityRefArrayPayload
	{
		public EntityRef[] Items;
	}

	public sealed class FlyweightLoadout
	{
		public List<string> Items = new List<string>();
	}

	public sealed class FlyweightEntityRefBag
	{
		public EntityRef Target;

		public List<int> Items = new List<int>();
	}

	public sealed class FlyweightImmutableConfig
	{
		public FlyweightImmutableConfig(int value)
		{
			Value = value;
		}

		public int Value { get; }
	}

	public sealed class CopyingLoadoutPolicy : IFlyweightPayloadPolicy
	{
		public int FreezeCount;

		public object Freeze(object payload)
		{
			var source = (FlyweightLoadout)payload;
			var copy = new FlyweightLoadout();
			copy.Items.AddRange(source.Items);
			FreezeCount++;
			return copy;
		}

		public byte[] GetCanonicalBytes(object payload)
		{
			return Encoding.UTF8.GetBytes(string.Join("|", ((FlyweightLoadout)payload).Items));
		}
	}

	public sealed class ImmutableConfigPolicy : IFlyweightPayloadPolicy
	{
		public object Freeze(object payload)
		{
			return payload;
		}

		public byte[] GetCanonicalBytes(object payload)
		{
			return Encoding.UTF8.GetBytes(((FlyweightImmutableConfig)payload).Value.ToString());
		}
	}

	public sealed class PassthroughPolicy : IFlyweightPayloadPolicy
	{
		public object Freeze(object payload)
		{
			return payload;
		}

		public byte[] GetCanonicalBytes(object payload)
		{
			return Encoding.UTF8.GetBytes(payload.GetType().Name);
		}
	}

	public sealed class WrongTypeFreezePolicy : IFlyweightPayloadPolicy
	{
		public object Freeze(object payload)
		{
			return 42;
		}

		public byte[] GetCanonicalBytes(object payload)
		{
			return Encoding.UTF8.GetBytes("wrong");
		}
	}

	public sealed class NullCanonicalPolicy : IFlyweightPayloadPolicy
	{
		public object Freeze(object payload)
		{
			return payload;
		}

		public byte[] GetCanonicalBytes(object payload)
		{
			return null;
		}
	}
}