//
//  Copyright (C) 2026 Futsal5Lab contributors
//
//  This program is free software; you can redistribute it and/or modify
//  it under the terms of the GNU General Public License as published by
//  the Free Software Foundation; either version 3 of the License, or
//  (at your option) any later version.
//
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Reflection;
using Newtonsoft.Json.Serialization;

namespace Futsal5Lab.Core.Common
{
	/// <summary>
	/// Lista blanca de tipos para la deserialización JSON con <c>$type</c>.
	///
	/// LongoMatch 1.1.1 usaba TypeNameHandling.Objects sin restricción, de modo que un
	/// proyecto o plantilla manipulado podía instanciar tipos arbitrarios de .NET
	/// (ejecución remota de código). Aquí solo se aceptan:
	///  - tipos de los ensamblados de la aplicación (prefijo «LongoMatch.»);
	///  - colecciones genéricas de System.Collections.Generic / ObjectModel cuyos
	///    argumentos sean a su vez aceptables;
	///  - un pequeño conjunto de tipos primitivos de System.
	/// Los nombres de tipo y ensamblado que escribe el original se mantienen, lo que
	/// garantiza la compatibilidad de ficheros en ambos sentidos.
	/// </summary>
	public class SafeTypeBinder : ISerializationBinder
	{
		public static readonly SafeTypeBinder Instance = new SafeTypeBinder ();

		static readonly HashSet<string> allowedSystemTypes = new HashSet<string> (StringComparer.Ordinal) {
			"System.String", "System.Int16", "System.Int32", "System.Int64", "System.UInt16",
			"System.UInt32", "System.UInt64", "System.Byte", "System.SByte", "System.Boolean",
			"System.Double", "System.Single", "System.Decimal", "System.Char", "System.DateTime",
			"System.DateTimeOffset", "System.TimeSpan", "System.Guid", "System.Version", "System.Object",
			"System.Nullable`1",
			"System.Collections.Generic.List`1",
			"System.Collections.Generic.Dictionary`2",
			"System.Collections.Generic.SortedDictionary`2",
			"System.Collections.Generic.HashSet`1",
			"System.Collections.Generic.KeyValuePair`2",
			"System.Collections.ObjectModel.ObservableCollection`1",
			"System.Collections.ObjectModel.Collection`1",
		};

		readonly DefaultSerializationBinder inner = new DefaultSerializationBinder ();
		readonly ConcurrentDictionary<Tuple<string, string>, Type> cache =
			new ConcurrentDictionary<Tuple<string, string>, Type> ();

		public Type BindToType (string assemblyName, string typeName)
		{
			// Ficheros de LongoMatch 1.1.1 y de las versiones previas con el nombre Futsal5Lab
			assemblyName = Rename (assemblyName);
			typeName = Rename (typeName);

			return cache.GetOrAdd (Tuple.Create (assemblyName, typeName), key => {
				Type type = inner.BindToType (key.Item1, key.Item2);
				if (!IsAllowed (type))
					throw new Newtonsoft.Json.JsonSerializationException (
						string.Format ("Type not allowed in documents: {0}, {1}", key.Item2, key.Item1));
				return type;
			});
		}

		static readonly string[] oldPrefixes = { "LongoMatch.", "Analizador" + "Match." };

		/// <summary>Cambia los espacios de nombres antiguos por los actuales, también dentro de tipos genéricos.</summary>
		static string Rename (string name)
		{
			if (string.IsNullOrEmpty (name))
				return name;
			foreach (var old in oldPrefixes)
				name = System.Text.RegularExpressions.Regex.Replace (name, @"(?<![\w.])" + System.Text.RegularExpressions.Regex.Escape (old), "Futsal5Lab.");
			return name;
		}

		public void BindToName (Type serializedType, out string assemblyName, out string typeName)
		{
			inner.BindToName (serializedType, out assemblyName, out typeName);
		}

		public static bool IsAllowed (Type type)
		{
			if (type == null)
				return false;
			if (type.IsArray)
				return IsAllowed (type.GetElementType ());
			if (type.IsGenericType) {
				if (!IsAllowedDefinition (type.GetGenericTypeDefinition ()))
					return false;
				foreach (Type arg in type.GetGenericArguments ()) {
					if (!IsAllowed (arg))
						return false;
				}
				return true;
			}
			return IsAllowedDefinition (type);
		}

		static bool IsAllowedDefinition (Type type)
		{
			if (IsApplicationAssembly (type.Assembly))
				return true;
			return type.FullName != null && allowedSystemTypes.Contains (type.FullName);
		}

		static bool IsApplicationAssembly (Assembly assembly)
		{
			string name = assembly.GetName ().Name;
			return name == "Futsal5Lab" || name.StartsWith ("Futsal5Lab.", StringComparison.Ordinal);
		}
	}
}
