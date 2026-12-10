using System;
using System.Collections.Generic;
using System.Reflection;

namespace HereticalSolutions
{
    /// <summary>
    /// Provides helpers for reflecting over the types loaded in the current application domain.
    /// </summary>
    public static class TypeHelpers
    {
        public static void GetAllTypesInAllAssemblies(
            out Type[] result)
        {
            List<Type> resultList = new List<Type>();

            foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                //ReflectionTypeLoadException: Exception of type 'System.Reflection.ReflectionTypeLoadException' was thrown.
                try
                {
                    foreach (Type type in assembly.GetTypes())
                    {
                        resultList.Add(type);
                    }
                }
                catch (ReflectionTypeLoadException e)
                {
                    foreach (Exception ex in e.LoaderExceptions)
                    {
                        Console.WriteLine(ex.Message);
                    }

                    continue;
                }
            }

            result = resultList.ToArray();
        }
    }
}
