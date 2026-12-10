#if RSA_SUPPORT

using System;
using System.Security.Cryptography;

using HereticalSolutions.Logging;

namespace HereticalSolutions.Persistence
{
	/// <summary>
	/// RSA encryption converter. Asymmetric — intended for key exchange /
	/// small payloads, not bulk data (documented size limits). Typically wraps an
	/// AES key (hybrid encryption pattern): RSA-encrypt the AES key, AES-encrypt
	/// the payload.
	/// </summary>
	/// <remarks>
	/// RSA can encrypt at most (keySize/8 - paddingOverhead) bytes per operation
	/// (e.g. 2048-bit key with OAEP-SHA256: 190 bytes). Larger payloads fail with
	/// a logged error naming the limit.
	/// </remarks>
	public partial class RsaEncryptionConverter
		: IDataConverter,
		  IDataConverterDescriptor,
		  IDataConverterWrapper
	{
		private readonly RSA publicKeyRsa;      // for encryption

		private readonly RSA privateKeyRsa;     // for decryption (null if public-only)

		private readonly IDataConverter innerDataConverter;

		private readonly ILogger logger;

		/// <summary>
		/// Creates an RSA converter. For encryption-only (public key), pass
		/// <paramref name="privateKeyRsa"/> as null — decryption will fail
		/// documented.
		/// </summary>
		public RsaEncryptionConverter(
			RSA publicKeyRsa,
			RSA privateKeyRsa,
			IDataConverter innerDataConverter,
			ILogger logger = null)
		{
			this.publicKeyRsa = publicKeyRsa ?? throw new ArgumentNullException(nameof(publicKeyRsa));

			this.privateKeyRsa = privateKeyRsa;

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
			var result = ReadAndConvert(
				context,
				typeof(TValue),
				out var valueObject);

			value = result
				? (TValue)valueObject
				: default;

			return result;
		}

		/// <inheritdoc/>
		public bool ReadAndConvert(
			DataConversionContext context,
			Type valueType,
			out object valueObject)
		{
			valueObject = default;

			if (privateKeyRsa == null)
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError("RSA CONVERTER HAS NO PRIVATE KEY — cannot decrypt");

				return false;
			}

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
				.LogError($"RSA CONVERTER CANNOT READ TYPE: {valueType.Name}");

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
					.LogError($"RSA CONVERTER CANNOT WRITE TYPE: {valueType.Name}");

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
					.LogError($"RSA CONVERTER CANNOT APPEND TYPE: {valueType.Name}");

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
		public string Describe() => $"RSA-OAEP(key={publicKeyRsa.KeySize}bit)";

		#endregion

		#region Encryption primitives

		private byte[] Encrypt(
			byte[] plainBytes)
		{
			int maxPayload = (publicKeyRsa.KeySize / 8) - 66; // OAEP-SHA256 overhead

			if (plainBytes.Length > maxPayload)
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError(
						$"RSA PAYLOAD TOO LARGE: {plainBytes.Length} bytes > {maxPayload} max for {publicKeyRsa.KeySize}-bit key with OAEP-SHA256. " +
						$"Use hybrid encryption (RSA-encrypt an AES key, AES-encrypt the payload)");

				return null;
			}

			try
			{
				return publicKeyRsa.Encrypt(
					plainBytes,
					RSAEncryptionPadding.OaepSHA256);
			}
			catch (Exception exception)
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError($"RSA ENCRYPTION FAILED: {exception.Message}");

				return null;
			}
		}

		private byte[] Decrypt(
			byte[] encryptedBytes)
		{
			try
			{
				return privateKeyRsa.Decrypt(
					encryptedBytes,
					RSAEncryptionPadding.OaepSHA256);
			}
			catch (Exception exception)
			{
				logger?
					.Prepare(GetType(), ESeverity.ERROR)
					.LogError($"RSA DECRYPTION FAILED: {exception.Message}");

				return null;
			}
		}

		#endregion
	}
}

#endif
