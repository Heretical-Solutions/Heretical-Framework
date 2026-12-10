using System;

namespace HereticalSolutions.TypeConversion
{
	public interface ITypeConverter<TTarget>
	{
		bool ConvertFromTargetType<TValue>(
			TTarget source,

			out TValue value);

		bool ConvertFromTargetType(
			Type valueType,
			TTarget source,

			out object valueObject);

		bool ConvertToTargetType<TValue>(
			TValue value,

			out TTarget result);

		bool ConvertToTargetType(
			Type valueType,
			object valueObject,

			out TTarget result);
	}
}
