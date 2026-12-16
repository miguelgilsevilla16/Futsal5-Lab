//
//  Copyright (C) 2026 AnalizadorMatch contributors
//
//  This program is free software; you can redistribute it and/or modify
//  it under the terms of the GNU General Public License as published by
//  the Free Software Foundation; either version 3 of the License, or
//  (at your option) any later version.
//
using System;
using System.IO;
using System.Linq;

namespace AnalizadorMatch.Core.Common
{
	/// <summary>
	/// Construcción segura de rutas a partir de nombres que pueden venir de ficheros
	/// importados (nombres de plantillas y equipos) o de la interfaz (nombres de bases
	/// de datos). En LongoMatch 1.1.1 se concatenaban sin validar, lo que permitía
	/// escribir o borrar ficheros fuera de su carpeta (path traversal).
	/// </summary>
	public static class SafePaths
	{
		// Caracteres inválidos en Windows (destino principal), sea cual sea el SO que ejecuta.
		static readonly char[] invalidChars = "<>:\"/\\|?*".ToCharArray ()
			.Concat (Enumerable.Range (0, 32).Select (i => (char)i)).ToArray ();

		static readonly string[] reservedNames = {
			"CON", "PRN", "AUX", "NUL",
			"COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
			"LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9"
		};

		/// <summary>
		/// Indica si <paramref name="name"/> se puede usar como un único nombre de fichero
		/// o carpeta: sin separadores, sin «..», sin caracteres inválidos ni nombres
		/// reservados de Windows y sin espacios o puntos finales.
		/// </summary>
		public static bool IsSafeFileName (string name)
		{
			if (string.IsNullOrWhiteSpace (name) || name.Length > 200)
				return false;
			if (name.IndexOfAny (invalidChars) >= 0)
				return false;
			if (name == "." || name == ".." || name.EndsWith (".", StringComparison.Ordinal) ||
			    name.EndsWith (" ", StringComparison.Ordinal))
				return false;
			string stem = name.Split ('.') [0].Trim ();
			if (reservedNames.Contains (stem, StringComparer.OrdinalIgnoreCase))
				return false;
			return true;
		}

		/// <summary>
		/// Combina <paramref name="baseDir"/> y <paramref name="name"/> + <paramref name="extension"/>
		/// comprobando que el resultado queda dentro de <paramref name="baseDir"/>.
		/// </summary>
		/// <exception cref="ArgumentException">Si el nombre no es seguro.</exception>
		public static string Combine (string baseDir, string name, string extension = "")
		{
			if (!IsSafeFileName (name))
				throw new ArgumentException (Catalog.GetString ("Invalid name: ") + name, nameof (name));
			string fullBase = Path.GetFullPath (baseDir);
			string path = Path.GetFullPath (Path.Combine (fullBase, name + (extension ?? "")));
			string prefix = fullBase.EndsWith (Path.DirectorySeparatorChar.ToString (), StringComparison.Ordinal) ?
				fullBase : fullBase + Path.DirectorySeparatorChar;
			if (!path.StartsWith (prefix, StringComparison.Ordinal))
				throw new ArgumentException (Catalog.GetString ("Invalid name: ") + name, nameof (name));
			return path;
		}
	}
}
