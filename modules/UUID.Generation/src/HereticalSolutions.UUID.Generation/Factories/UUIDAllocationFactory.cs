using System;
using System.Collections.Generic;

using HereticalSolutions.Logging;

namespace HereticalSolutions.UUID.Generation.Factories
{
	public class UUIDAllocationFactory
	{
		private readonly ILoggerResolver loggerResolver;

		public UUIDAllocationFactory(
			ILoggerResolver loggerResolver)
		{
			this.loggerResolver = loggerResolver;
		}

		public ByteUUIDAllocationController BuildByteUUIDAllocationController()
		{
			ILogger logger = loggerResolver?.GetLogger<ByteUUIDAllocationController>();

			return new ByteUUIDAllocationController(
				new Queue<byte>(),
				logger);
		}

		public UShortUUIDAllocationController BuildUShortUUIDAllocationController()
		{
			ILogger logger = loggerResolver?.GetLogger<ByteUUIDAllocationController>();

			return new UShortUUIDAllocationController(
				new Queue<ushort>(),
				logger);
		}

		public GUIDAllocationController BuildGUIDAllocationController()
		{
			return new GUIDAllocationController(
				new HashSet<Guid>());
		}

		public IUUIDAllocationController<TUUID> BuildAllocationController<TUUID>()
			where TUUID : struct
		{
			var exceptionLogger = loggerResolver?.GetDefaultLogger();

			switch (Type.GetTypeCode(typeof(TUUID)))
			{
				case TypeCode.Byte:
					return (IUUIDAllocationController<TUUID>)BuildByteUUIDAllocationController();

				case TypeCode.UInt16:
					return (IUUIDAllocationController<TUUID>)BuildUShortUUIDAllocationController();

				case TypeCode.Object when typeof(TUUID) == typeof(Guid):
					return (IUUIDAllocationController<TUUID>)BuildGUIDAllocationController();

				default:
					throw new NotSupportedException(
						exceptionLogger.TryFormatException(
							GetType(),
							$"Unsupported UUID type: {typeof(TUUID).Name}"));
			}
		}
	}
}
