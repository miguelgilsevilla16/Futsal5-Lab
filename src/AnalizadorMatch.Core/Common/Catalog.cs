//
//  Copyright (C) 2026 AnalizadorMatch contributors
//
//  This program is free software; you can redistribute it and/or modify
//  it under the terms of the GNU General Public License as published by
//  the Free Software Foundation; either version 3 of the License, or
//  (at your option) any later version.
//
//  Sustituye a Mono.Unix.Catalog (gettext) usado por LongoMatch 1.1.1.
//
using System;
using System.Globalization;
using System.IO;
using NGettext;

namespace AnalizadorMatch.Core.Common
{
	/// <summary>
	/// Catálogo de traducciones gettext (.mo). Mantiene la API de Mono.Unix.Catalog
	/// (GetString / GetPluralString) para no tocar el código portado.
	/// Si no se ha inicializado, devuelve el texto original (inglés).
	/// </summary>
	public static class Catalog
	{
		static ICatalog catalog;
		static readonly object syncRoot = new object ();

		/// <summary>
		/// Carga el dominio <paramref name="domain"/> desde
		/// <c>{localeDir}/{cultura}/LC_MESSAGES/{domain}.mo</c>.
		/// </summary>
		public static void Init (string domain, string localeDir, CultureInfo culture = null)
		{
			if (string.IsNullOrEmpty (domain))
				throw new ArgumentException ("domain");
			culture = culture ?? CultureInfo.CurrentUICulture;
			lock (syncRoot) {
				catalog = Directory.Exists (localeDir) ?
					new NGettext.Catalog (domain, localeDir, culture) : null;
			}
		}

		/// <summary>Vuelve al catálogo nulo (textos sin traducir).</summary>
		public static void Reset ()
		{
			lock (syncRoot) {
				catalog = null;
			}
		}

		public static string GetString (string text)
		{
			ICatalog c = catalog;
			return c == null ? text : c.GetString (text);
		}

		public static string GetPluralString (string singular, string plural, int n)
		{
			ICatalog c = catalog;
			if (c == null)
				return n == 1 ? singular : plural;
			return c.GetPluralString (singular, plural, n);
		}
	}
}
