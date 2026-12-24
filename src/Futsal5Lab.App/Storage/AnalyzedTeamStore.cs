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
using System.Linq;
using Newtonsoft.Json;

namespace Futsal5Lab.App.Storage
{
	/// <summary>Equipo que se analiza (Sénior, Juvenil…): agrupa sus partidos, temporadas y estadísticas.</summary>
	public class AnalyzedTeam
	{
		public Guid Id { get; set; } = Guid.NewGuid ();
		public string Name { get; set; }
		/// <summary>Plantilla de jugadores del equipo (pestaña Plantillas); se propone como local en sus partidos.</summary>
		public string Roster { get; set; }
		public DateTime Created { get; set; } = DateTime.UtcNow;
	}

	/// <summary>Lista de equipos analizados en «equipos.json», junto a la base de datos. JSON sin tipos (no pasa por el binder).</summary>
	public class AnalyzedTeamStore
	{
		readonly string path;
		List<AnalyzedTeam> teams;

		public AnalyzedTeamStore (string baseDir)
		{
			path = Path.Combine (baseDir, "equipos.json");
			try {
				teams = File.Exists (path) ? JsonConvert.DeserializeObject<List<AnalyzedTeam>> (File.ReadAllText (path)) : null;
			} catch (Exception) {
				// Fichero dañado: se guarda aparte para no perderlo y se empieza de cero
				try {
					File.Copy (path, path + ".dañado", true);
				} catch (Exception) {
				}
				teams = null;
			}
			teams ??= new List<AnalyzedTeam> ();
		}

		public IReadOnlyList<AnalyzedTeam> All => teams.OrderBy (t => t.Name, StringComparer.CurrentCultureIgnoreCase).ToList ();

		public AnalyzedTeam Get (Guid id) => teams.FirstOrDefault (t => t.Id == id);

		public bool Exists (string name) => teams.Any (t => string.Equals (t.Name.Trim (), name?.Trim (), StringComparison.CurrentCultureIgnoreCase));

		public AnalyzedTeam Add (string name, string roster)
		{
			var t = new AnalyzedTeam { Name = name.Trim (), Roster = roster };
			teams.Add (t);
			Save ();
			return t;
		}

		public void Update (AnalyzedTeam t)
		{
			Save ();
		}

		public void Remove (Guid id)
		{
			teams.RemoveAll (t => t.Id == id);
			Save ();
		}

		void Save ()
		{
			string tmp = path + ".tmp";
			File.WriteAllText (tmp, JsonConvert.SerializeObject (teams, Formatting.Indented));
			File.Move (tmp, path, true);
		}
	}
}
