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
using Futsal5Lab;
using Futsal5Lab.Core.Common;
using Futsal5Lab.Core.Interfaces;
using Futsal5Lab.Core.Store.Templates;
using Futsal5Lab.App.Storage;

namespace Futsal5Lab.App
{
	/// <summary>
	/// Servicios de datos de la aplicación: base de datos de proyectos (formato FileDB del
	/// Programa A) y plantillas. Datos en Documentos/Futsal5Lab.
	/// </summary>
	public class AppServices
	{
		public const string DEFAULT_DB = "Principal";

		public static string DefaultBaseDir => Path.Combine (Environment.GetFolderPath (Environment.SpecialFolder.Personal), "Futsal5Lab");

		public AppServices (string baseDir = null)
		{
			// Español por defecto (la aplicación se distribuye en español); textos del núcleo vía gettext.
			Catalog.Init ("futsal5lab", Path.Combine (AppContext.BaseDirectory, "locale"), new System.Globalization.CultureInfo ("es-ES"));
			BaseDir = baseDir ?? DefaultBaseDir;
			Directory.CreateDirectory (Path.Combine (BaseDir, "db"));
			Directory.CreateDirectory (Path.Combine (BaseDir, "templates"));
			// Preferencias en la misma carpeta. No se usa Config.Load(): carga recursos gráficos de GTK.
			Config.ConfigDir = BaseDir;
			ConfigState state = null;
			if (File.Exists (Config.ConfigFile)) {
				try {
					state = Serializer.Load<ConfigState> (Config.ConfigFile);
				} catch (Exception ex) {
					Log.Exception (ex);
				}
			}
			Config.LoadState (state ?? new ConfigState ());
			// Proyectos y plantillas con almacenamiento propio, en las mismas carpetas y formato de siempre
			DB = new ProjectStore (Path.Combine (BaseDir, "db", DEFAULT_DB + ".ldb")); // misma carpeta que versiones anteriores
			AnalyzedTeams = new AnalyzedTeamStore (BaseDir);
			string templates = Path.Combine (BaseDir, "templates");
			Dashboards = new TemplateStore<Dashboard> (Path.Combine (templates, "analysis"), Constants.CAT_TEMPLATE_EXT, n => Dashboard.DefaultTemplate (20));
			Dashboards.Create (Catalog.GetString ("Default dashboard"));
			Teams = new TemplateStore<Team> (Path.Combine (templates, "teams"), Constants.TEAMS_TEMPLATE_EXT, n => Team.DefaultTemplate (20));
			foreach (var (name, team) in new [] { ("Home team", "Home"), ("Away team", "Away") }) {
				var t = Team.DefaultTemplate (20);
				t.Name = Catalog.GetString (name);
				t.TeamName = Catalog.GetString (team);
				t.Static = true;
				Teams.Register (t);
			}
			var futsal = Futsal5Lab.App.Templates.FutsalTemplate.Create ();
			futsal.Static = true; // del sistema: se duplica para modificarla
			Dashboards.Register (futsal);
		}

		public string BaseDir { get; private set; }

		public ProjectStore DB { get; private set; }

		/// <summary>Equipos que se analizan («Mis equipos»).</summary>
		public AnalyzedTeamStore AnalyzedTeams { get; private set; }

		public TemplateStore<Dashboard> Dashboards { get; private set; }

		public TemplateStore<Team> Teams { get; private set; }
	}
}
