//
//  Copyright (C) 2026 Futsal5Lab contributors
//
//  This program is free software; you can redistribute it and/or modify
//  it under the terms of the GNU General Public License as published by
//  the Free Software Foundation; either version 3 of the License, or
//  (at your option) any later version.
//
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;

namespace Futsal5Lab.App.Storage
{
	/// <summary>
	/// Copias de seguridad en un zip por copia: partidos, equipos, plantillas y preferencias (los vídeos no, por tamaño).
	/// Se hacen al abrir, antes de cargar los datos, y se conservan las últimas KEEP. Restaurar deja los datos como
	/// estaban en la copia; antes guarda otra copia del estado actual, así que también se puede deshacer.
	/// </summary>
	public static class BackupService
	{
		public const string PREFIX = "Futsal5Lab-copia-", BEFORE_RESTORE = "Futsal5Lab-antes-de-restaurar-";
		const string PENDING = "restaurar.pendiente", TEAMS = "equipos.json";
		public const int KEEP = 10;

		/// <summary>Carpeta por defecto: fuera de la de datos, para que borrar una no se lleve la otra.</summary>
		public static string DefaultDir (string baseDir) => baseDir.TrimEnd ('\\', '/') + " copias";

		/// <summary>Copias que hay en la carpeta, la más reciente primero.</summary>
		public static List<FileInfo> List (string dir) =>
			!Directory.Exists (dir) ? new List<FileInfo> () :
				new DirectoryInfo (dir).GetFiles (PREFIX + "*.zip").OrderByDescending (f => f.Name, StringComparer.Ordinal).ToList ();

		/// <summary>Toca copia: pasaron los días indicados desde la última (0 = desactivada).</summary>
		public static bool IsDue (string dir, int everyDays, DateTime now)
		{
			if (everyDays <= 0)
				return false;
			var last = List (dir).FirstOrDefault ();
			// Por día natural: con «cada día», abrir hoy por la mañana cuenta aunque ayer se copiara por la tarde
			return last == null || (now.Date - last.LastWriteTime.Date).TotalDays >= everyDays;
		}

		static IEnumerable<string> DataFiles (string baseDir)
		{
			foreach (string sub in new [] { "db", "templates" }) {
				string dir = Path.Combine (baseDir, sub);
				if (!Directory.Exists (dir))
					continue;
				foreach (string f in Directory.EnumerateFiles (dir, "*", SearchOption.AllDirectories)) {
					string rel = Path.GetRelativePath (baseDir, f);
					if (!rel.EndsWith (".tmp") && !rel.Split ('/', '\\').Any (p => p.EndsWith (".backup")))
						yield return f;
				}
			}
			foreach (string f in Directory.EnumerateFiles (baseDir, "*.json"))
				yield return f;
		}

		/// <summary>Hace una copia y devuelve su ruta. Se escribe con otro nombre y se renombra al final: una copia a medias nunca cuenta como buena.</summary>
		public static string Create (string baseDir, string dir, DateTime now, string prefix = PREFIX)
		{
			Directory.CreateDirectory (dir);
			string path = Path.Combine (dir, prefix + now.ToString ("yyyy-MM-dd-HHmmss") + ".zip"), tmp = path + ".tmp";
			try {
				using (var zip = ZipFile.Open (tmp, ZipArchiveMode.Create))
					foreach (string f in DataFiles (baseDir).ToList ())
						zip.CreateEntryFromFile (f, Path.GetRelativePath (baseDir, f).Replace ('\\', '/'));
				File.Move (tmp, path, true);
			} finally {
				File.Delete (tmp);
			}
			if (prefix == PREFIX)
				foreach (var old in List (dir).Skip (KEEP))
					old.Delete ();
			return path;
		}

		/// <summary>Es una copia de esta app: tiene partidos o plantillas.</summary>
		public static bool IsValid (string zipPath)
		{
			try {
				using var zip = ZipFile.OpenRead (zipPath);
				return zip.Entries.Any (e => e.FullName.StartsWith ("db/") || e.FullName.StartsWith ("templates/"));
			} catch (Exception) {
				return false;
			}
		}

		/// <summary>Deja apuntada una restauración para el próximo arranque (con los datos aún sin cargar).</summary>
		public static void ScheduleRestore (string baseDir, string zipPath) =>
			File.WriteAllText (Path.Combine (baseDir, PENDING), zipPath);

		/// <summary>Al arrancar: hace la restauración apuntada, si la hay. Devuelve true si restauró.</summary>
		public static bool ApplyPendingRestore (string baseDir, DateTime now)
		{
			string pending = Path.Combine (baseDir, PENDING);
			if (!File.Exists (pending))
				return false;
			string zip = File.ReadAllText (pending).Trim ();
			File.Delete (pending); // una sola vez, aunque falle: no se queda en bucle
			Restore (baseDir, zip, now);
			return true;
		}

		/// <summary>Sustituye partidos, equipos y plantillas por los de la copia. Las preferencias no se tocan.</summary>
		public static void Restore (string baseDir, string zipPath, DateTime now)
		{
			if (!IsValid (zipPath))
				throw new InvalidDataException ("El fichero no es una copia de seguridad de Futsal5 Lab.");
			string temp = Path.Combine (baseDir, "restaurando"), old = Path.Combine (baseDir, "sustituido");
			foreach (string d in new [] { temp, old })
				if (Directory.Exists (d))
					Directory.Delete (d, true);
			// Primero se extrae todo aparte (ExtractToDirectory rechaza rutas fuera de la carpeta): si el zip está mal no se toca nada
			ZipFile.ExtractToDirectory (zipPath, temp);
			Create (baseDir, Path.GetDirectoryName (Path.GetFullPath (zipPath)), now, BEFORE_RESTORE);
			Directory.CreateDirectory (old);
			var names = new [] { "db", "templates", TEAMS };
			var moved = new List<string> ();
			try {
				foreach (string n in names) {
					Move (Path.Combine (baseDir, n), Path.Combine (old, n));
					moved.Add (n);
					Move (Path.Combine (temp, n), Path.Combine (baseDir, n));
				}
			} catch (Exception) {
				// Algo está en uso: se vuelve a dejar todo como estaba
				foreach (string n in moved) {
					Remove (Path.Combine (baseDir, n));
					Move (Path.Combine (old, n), Path.Combine (baseDir, n));
				}
				throw;
			}
			Directory.Delete (temp, true);
			Directory.Delete (old, true);
		}

		static void Move (string from, string to)
		{
			if (Directory.Exists (from))
				Directory.Move (from, to);
			else if (File.Exists (from))
				File.Move (from, to);
		}

		static void Remove (string path)
		{
			if (Directory.Exists (path))
				Directory.Delete (path, true);
			else
				File.Delete (path);
		}
	}
}
