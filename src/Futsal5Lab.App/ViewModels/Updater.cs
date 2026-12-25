//
//  Copyright (C) 2026 Futsal5Lab contributors
//
//  This program is free software; you can redistribute it and/or modify
//  it under the terms of the GNU General Public License as published by
//  the Free Software Foundation; either version 3 of the License, or
//  (at your option) any later version.
//
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;

namespace Futsal5Lab.App.ViewModels
{
	/// <summary>Versión publicada en GitHub: página, instalador y fichero de sumas SHA-256 (si están).</summary>
	public record ReleaseInfo (string Version, string Url, string InstallerName, string InstallerUrl, string ChecksumsUrl);

	/// <summary>
	/// Actualización con un clic de la app instalada: descarga el instalador de la versión nueva, comprueba su SHA-256
	/// con el fichero SHA256SUMS.txt de la misma versión y lo lanza en silencio sobre la carpeta actual. El instalador
	/// espera a que se cierre la app, conserva los accesos directos que había y la vuelve a abrir.
	/// La copia portable no se actualiza sola: abre la página de descarga.
	/// </summary>
	public static class Updater
	{
		public const string CHECKSUMS = "SHA256SUMS.txt";

		/// <summary>Lee la respuesta de «releases/latest». Null si no es más nueva o no se entiende.</summary>
		public static ReleaseInfo Parse (string json, Version current)
		{
			try {
				var o = JObject.Parse (json);
				string tag = (string)o ["tag_name"];
				if (tag == null || !Version.TryParse (tag.TrimStart ('v', 'V'), out var v))
					return null;
				var norm = new Version (v.Major, v.Minor, Math.Max (0, v.Build));
				if (norm <= current)
					return null;
				var assets = (o ["assets"] as JArray)?.OfType<JObject> ().ToList () ?? new System.Collections.Generic.List<JObject> ();
				var setup = assets.FirstOrDefault (a => ((string)a ["name"] ?? "").EndsWith ("-setup-win64.exe", StringComparison.OrdinalIgnoreCase));
				var sums = assets.FirstOrDefault (a => string.Equals ((string)a ["name"], CHECKSUMS, StringComparison.OrdinalIgnoreCase));
				return new ReleaseInfo (norm.ToString (3), (string)o ["html_url"] ?? AppInfo.RELEASES_URL,
					(string)setup? ["name"], (string)setup? ["browser_download_url"], (string)sums? ["browser_download_url"]);
			} catch (Exception) {
				return null;
			}
		}

		/// <summary>La app instalada lleva el desinstalador al lado; la portable no.</summary>
		public static Func<bool> IsInstalled = () =>
			OperatingSystem.IsWindows () && File.Exists (Path.Combine (AppContext.BaseDirectory, "Desinstalar.exe"));

		/// <summary>Se puede actualizar con un clic: app instalada y versión con instalador y sumas.</summary>
		public static bool CanAutoUpdate (ReleaseInfo r) =>
			r?.InstallerUrl != null && r.ChecksumsUrl != null && IsInstalled ();

		/// <summary>Suma SHA-256 de un fichero en la línea «suma  nombre» (formato de sha256sum). Null si no está.</summary>
		public static string ChecksumFor (string sums, string fileName)
		{
			foreach (var line in (sums ?? "").Split ('\n')) {
				var parts = line.Trim ().Split (new [] { ' ', '\t' }, 2, StringSplitOptions.RemoveEmptyEntries);
				if (parts.Length == 2 && parts [1].Trim ().TrimStart ('*') == fileName && parts [0].Length == 64)
					return parts [0].ToLowerInvariant ();
			}
			return null;
		}

		/// <summary>Descarga a un fichero informando del progreso (0–1). Las pruebas la sustituyen.</summary>
		public static Func<string, string, IProgress<double>, CancellationToken, Task> DownloadFile = async (url, path, progress, ct) => {
			using var http = NewClient (TimeSpan.FromMinutes (30));
			using var resp = await http.GetAsync (url, HttpCompletionOption.ResponseHeadersRead, ct);
			resp.EnsureSuccessStatusCode ();
			long total = resp.Content.Headers.ContentLength ?? 0;
			await using var src = await resp.Content.ReadAsStreamAsync (ct);
			await using var dst = File.Create (path);
			var buffer = new byte [1 << 16];
			long done = 0;
			int n;
			while ((n = await src.ReadAsync (buffer, ct)) > 0) {
				await dst.WriteAsync (buffer.AsMemory (0, n), ct);
				done += n;
				if (total > 0)
					progress?.Report ((double)done / total);
			}
		};

		/// <summary>Descarga un texto corto (el fichero de sumas). Las pruebas la sustituyen.</summary>
		public static Func<string, CancellationToken, Task<string>> DownloadText = async (url, ct) => {
			using var http = NewClient (TimeSpan.FromSeconds (30));
			return await http.GetStringAsync (url, ct);
		};

		static HttpClient NewClient (TimeSpan timeout)
		{
			var http = new HttpClient { Timeout = timeout };
			http.DefaultRequestHeaders.UserAgent.ParseAdd ("Futsal5Lab/" + AppInfo.VersionText);
			return http;
		}

		/// <summary>Descarga el instalador y comprueba su SHA-256. Devuelve su ruta; si algo falla lanza una excepción
		/// con un mensaje para el usuario y borra lo descargado.</summary>
		public static async Task<string> Download (ReleaseInfo r, IProgress<double> progress, CancellationToken ct = default)
		{
			string dir = Path.Combine (Path.GetTempPath (), "Futsal5Lab-actualizacion");
			Directory.CreateDirectory (dir);
			// El nombre viene de GitHub: solo el nombre de fichero, nunca una ruta
			string path = Path.Combine (dir, Path.GetFileName (r.InstallerName));
			string sums = await DownloadText (r.ChecksumsUrl, ct);
			string expected = ChecksumFor (sums, r.InstallerName)
				?? throw new InvalidOperationException ("La versión " + r.Version + " no trae la suma de comprobación del instalador.");
			try {
				await DownloadFile (r.InstallerUrl, path, progress, ct);
				string actual;
				using (var f = File.OpenRead (path))
					actual = Convert.ToHexString (SHA256.HashData (f)).ToLowerInvariant ();
				if (actual != expected)
					throw new InvalidOperationException ("El instalador descargado no coincide con la suma publicada. Vuelve a intentarlo.");
				return path;
			} catch {
				try { File.Delete (path); } catch (Exception) { }
				throw;
			}
		}

		/// <summary>Orden para el instalador: en silencio, sobre la carpeta actual, esperando a este proceso y reabriendo.
		/// /D tiene que ir al final y sin comillas (regla de NSIS).</summary>
		public static ProcessStartInfo StartInfo (string installer, string installDir, int pid) =>
			new ProcessStartInfo (installer, "/S /UPDATE /PID=" + pid + " /D=" + installDir.TrimEnd ('\\', '/')) {
				UseShellExecute = true, Verb = "runas"
			};

		/// <summary>Lanza el instalador. Devuelve false si el usuario no da permiso (UAC). Las pruebas la sustituyen.</summary>
		public static Func<ProcessStartInfo, bool> Launch = psi => {
			try {
				return Process.Start (psi) != null;
			} catch (System.ComponentModel.Win32Exception ex) when (ex.NativeErrorCode == 1223) {
				return false;
			}
		};

		/// <summary>Cierra la app (guarda y sale) para que el instalador pueda sustituir los ficheros.</summary>
		public static Action Shutdown = () =>
			(Avalonia.Application.Current?.ApplicationLifetime as Avalonia.Controls.ApplicationLifetimes.IClassicDesktopStyleApplicationLifetime)?.Shutdown ();
	}
}
