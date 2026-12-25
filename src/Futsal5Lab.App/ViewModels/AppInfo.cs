//
//  Copyright (C) 2026 Futsal5Lab contributors
//
//  This program is free software; you can redistribute it and/or modify
//  it under the terms of the GNU General Public License as published by
//  the Free Software Foundation; either version 3 of the License, or
//  (at your option) any later version.
//
using System;
using System.IO;
using System.Net.Http;
using System.Threading.Tasks;

namespace Futsal5Lab.App.ViewModels
{
	/// <summary>Versión, enlaces del proyecto y comprobación de versiones nuevas.</summary>
	public static class AppInfo
	{
		public const string REPO = "miguelgilsevilla16/Futsal5-Lab";
		public const string SOURCE_URL = "https://github.com/" + REPO;
		public const string RELEASES_URL = SOURCE_URL + "/releases";
		/// <summary>Buzón de sugerencias (formulario de Tally). Solo se le pasa la versión de la app.</summary>
		public static string SuggestionsUrl => "https://tally.so/r/Z9JLR5?version=" + VersionText;
		const string LATEST_API = "https://api.github.com/repos/" + REPO + "/releases/latest";

		/// <summary>Versión de la app (1.0.0), la misma que pone el instalador.</summary>
		public static Version Current {
			get {
				var v = typeof (AppInfo).Assembly.GetName ().Version ?? new Version (0, 0, 0);
				return new Version (v.Major, v.Minor, Math.Max (0, v.Build));
			}
		}

		public static string VersionText => Current.ToString (3);

		/// <summary>Carpeta del registro de errores (Documentos/Futsal5Lab).</summary>
		public static string LogDir => Path.Combine (Environment.GetFolderPath (Environment.SpecialFolder.Personal), "Futsal5Lab");

		/// <summary>Fichero de la app instalada (licencia, avisos de terceros, guía rápida).</summary>
		public static string Bundled (string name) => Path.Combine (AppContext.BaseDirectory, name);

		/// <summary>Descarga la última versión publicada. Las pruebas la sustituyen; sin red o con error devuelve null.</summary>
		public static Func<Task<string>> FetchLatest = async () => {
			try {
				using var http = new HttpClient { Timeout = TimeSpan.FromSeconds (6) };
				http.DefaultRequestHeaders.UserAgent.ParseAdd ("Futsal5Lab/" + VersionText);
				http.DefaultRequestHeaders.Accept.ParseAdd ("application/vnd.github+json");
				return await http.GetStringAsync (LATEST_API);
			} catch (Exception) {
				return null;
			}
		};

		/// <summary>Abre una página o un fichero con el programa del sistema.</summary>
		public static void Open (string target)
		{
			try {
				System.Diagnostics.Process.Start (new System.Diagnostics.ProcessStartInfo (target) { UseShellExecute = true });
			} catch (Exception ex) {
				Futsal5Lab.Core.Common.Log.Exception (ex);
			}
		}
	}
}
