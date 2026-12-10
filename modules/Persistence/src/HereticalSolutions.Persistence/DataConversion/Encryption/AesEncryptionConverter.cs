#if AES_SUPPORT

using System;
using System.Security.Cryptography;

using HereticalSolutions.Logging;

namespace HereticalSolutions.Persistence
{
	/// <summary>
	/// AES encryption converter. Key/IV via constructor; CBC mode with
	/// PKCS7 padding. The IV is prepended to the ciphertext (first 16 bytes).
	/// </summary>
	public partial class AesEncryptionConverter
		: IDataConverter,
		  IDataConverterDescriptor,
		  IDataConverterWrapper
	{
		private readonly byte[] key;

		private readonly IDataConverter innerDataConverter;

		private readonly ILogger logger;

		public AesEncryptionConverter(
			byte[] key,
			IDataConverter innerDataConverter,
			ILogger logger = null)
		{
			if (key == null || (key.Length != 16 && key.Length != 24 && key.Length != 32))
			{
				throw new ArgumentException(
					"AES key must be 16, 24, or 32 bytes",
					nameof(key));
			}

			this.key = key;

			this.innerDataConverter = innerDataConverter;

			this.logger = logger;
		}

		#region IDataConverter

		#region Read

		/// <inheritdoc/>
		public bool ReadAndConvert<TValue>(
			DataConversionContext context,
			out TValue value)
		{
			if (!innerDataConverter.ReadAndConvert<byte[]>(
				context,
				out var encryptedBytes))
			{
				value = default;

				return false;
			}

			var decryptedBytes = Decrypt(encryptedBytes);

			if (decryptedBytes == null)
			{
				value = default;

				return false;
			}

			// The decrypted bytes are the serialized form — convert via the byte
			// array type converter chain (Stage 12.1)
			if (typeof(TValue) == typeof(byte[]))
			{
				value = (TValue)(object)decryptedBytes;

				return true;
			}

			if (typeof(TValue) == typeof(string))
			{
				value = (TValue)(object)System.Text.Encoding.UTF8.GetString(decryptedBytes);

				return true;
			}

			logger?
				.Prepare(GetType(), ESeverity.ERROR)
				.LogError($"AES CONVERTER CANNOT READ TYPE: {typeof(TValue).Name}");

			value = default;

			return false;
		}

		/// <inheritdoc/>
		public bool ReadAndConvert(
			DataConversionContext context,
			Type valueType,
			out object valueObject)
		{
			valueObject = default;

			if (!innerDataConverter.ReadAndConvert<byte[]>(
				context,
				out var encryptedBytes))
			{
				return false;
			}

			var decryptedBytes = Decrypt(encryptedBytes);

			if (decryptedBytes == null)
			{
				return false;
			}

			if (valueType == typeof(byte[]))
			{
				valueObject = decryptedBytes;

				return true;
			}

			if (valueType == typeof(string))
			{
				valueObject = System.Text.Encoding.UTF8.GetString(decryptedBytes);

				return true;
			}

			logger?
				.Prepare(GetType(), ESeverity.ERROR)
				.LogError($"AES CONVERTER CANNOT READ TYPE: {valueType.Name}");

			return false;
		}

		#endregion

		#region Write

		/// <inheritdoc/>
		public bool ConvertAndWrite<TValue>(
			DataConversionContext context,
			TValue value)
		{
			return ConvertAndWrite(
				context,
				typeof(TValue),
				value);
		}

		/// <inheritdoc/>
		public bool ConvertAndWrite(
			DataConversionContext context,
			Type valueType,
			object valueObject)
		{
			byte[] plainBytes;

			if (valueType == typeof(byte[]))
			{
				plainBytes = (byte[])valueObject;
			}
			else if (valueType == typeof(string))
			{
				plainBytes = System.Text.Encoding.UTF8.GetBytes((string)valueObject);
			}
			else
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError($"AES CONVERTER CANNOT WRITE TYPE: {valueType.Name}");

				return false;
			}

			var encryptedBytes = Encrypt(plainBytes);

			if (encryptedBytes == null)
			{
				return false;
			}

			return innerDataConverter.ConvertAndWrite<byte[]>(
				context,
				encryptedBytes);
		}

		#endregion

		#region Append

		/// <inheritdoc/>
		public bool ConvertAndAppend<TValue>(
			DataConversionContext context,
			TValue value)
		{
			return ConvertAndAppend(
				context,
				typeof(TValue),
				value);
		}

		/// <inheritdoc/>
		public bool ConvertAndAppend(
			DataConversionContext context,
			Type valueType,
			object valueObject)
		{
			byte[] plainBytes;

			if (valueType == typeof(byte[]))
			{
				plainBytes = (byte[])valueObject;
			}
			else if (valueType == typeof(string))
			{
				plainBytes = System.Text.Encoding.UTF8.GetBytes((string)valueObject);
			}
			else
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError($"AES CONVERTER CANNOT APPEND TYPE: {valueType.Name}");

				return false;
			}

			var encryptedBytes = Encrypt(plainBytes);

			if (encryptedBytes == null)
			{
				return false;
			}

			return innerDataConverter.ConvertAndAppend<byte[]>(
				context,
				encryptedBytes);
		}

		#endregion

		#endregion

		#region IDataConverterWrapper

		/// <inheritdoc/>
		public IDataConverter Inner => innerDataConverter;

		#endregion

		#region IDataConverterDescriptor

		/// <inheritdoc/>
		public bool AcceptsInput(Type type) => type == typeof(byte[]) || type == typeof(string);

		/// <inheritdoc/>
		public Type OutputType => typeof(byte[]);

		/// <inheritdoc/>
		public string Describe() => $"AES-CBC(key={key.Length * 8}bit)";

		#endregion

		#region Encryption primitives

		private byte[] Encrypt(
			byte[] plainBytes)
		{
			try
			{
				using (var aes = Aes.Create())
				{
					aes.Key = key;

					aes.Mode = CipherMode.CBC;

					aes.Padding = PaddingMode.PKCS7;

					aes.GenerateIV();

					using (var encryptor = aes.CreateEncryptor())
					{
						var cipherBytes = encryptor.TransformFinalBlock(
							plainBytes, 0, plainBytes.Length);

						// Prepend the IV
						var result = new byte[aes.IV.Length + cipherBytes.Length];

						Buffer.BlockCopy(aes.IV, 0, result, 0, aes.IV.Length);

						Buffer.BlockCopy(cipherBytes, 0, result, aes.IV.Length, cipherBytes.Length);

						return result;
					}
				}
			}
			catch (Exception exception)
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError($"AES ENCRYPTION FAILED: {exception.Message}");

				return null;
			}
		}

		private byte[] Decrypt(
			byte[] encryptedBytes)
		{
			try
			{
				using (var aes = Aes.Create())
				{
					aes.Key = key;

					aes.Mode = CipherMode.CBC;

					aes.Padding = PaddingMode.PKCS7;

					// Extract the IV (first 16 bytes)
					var iv = new byte[16];

					Buffer.BlockCopy(encryptedBytes, 0, iv, 0, 16);

					aes.IV = iv;

					using (var decryptor = aes.CreateDecryptor())
					{
						return decryptor.TransformFinalBlock(
							encryptedBytes, 16, encryptedBytes.Length - 16);
					}
				}
			}
			catch (Exception exception)
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError($"AES DECRYPTION FAILED: {exception.Message}");

				return null;
			}
		}

		#endregion
	}
}

#endif
