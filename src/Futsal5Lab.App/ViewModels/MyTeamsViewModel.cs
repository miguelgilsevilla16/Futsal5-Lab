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
using System.Collections.ObjectModel;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Futsal5Lab.App.Storage;
using Futsal5Lab.Core.Store;
using Futsal5Lab.Core.Store.Templates;

namespace Futsal5Lab.App.ViewModels
{
	/// <summary>Tarjeta de «Mis equipos»: un equipo analizado con su resumen.</summary>
	public partial class TeamCard : ObservableObject
	{
		public AnalyzedTeam Team { get; init; }
		public string Name => Team.Name;
		public int Matches { get; init; }
		public string Summary { get; init; }
		public Avalonia.Media.Imaging.Bitmap Shield { get; init; }
		public bool HasShield => Shield != null;
		public string Initial => string.IsNullOrEmpty (Team.Name) ? "?" : Team.Name.Substring (0, 1).ToUpperInvariant ();
		/// <summary>Primer clic en «Eliminar» pide confirmación.</summary>
		[ObservableProperty] bool confirmDelete;
	}

	/// <summary>
	/// «Mis equipos»: pantalla al abrir la app. Cada equipo analizado (Sénior, Juvenil…) tiene sus partidos,
	/// temporadas y estadísticas; al entrar en uno, el resto de la app solo muestra lo suyo.
	/// </summary>
	public partial class MyTeamsViewModel : ObservableObject
	{
		/// <summary>Opción de la lista de plantillas: crear una plantilla de jugadores nueva con el nombre del equipo.</summary>
		public const string NEW_ROSTER = "Crear plantilla nueva";

		readonly AppServices services;

		public MyTeamsViewModel (AppServices services)
		{
			this.services = services;
			Migrate ();
			Reload ();
		}

		public ObservableCollection<TeamCard> Cards { get; } = new ObservableCollection<TeamCard> ();

		public bool HasTeams => Cards.Count > 0;

		[ObservableProperty, NotifyCanExecuteChangedFor (nameof (CreateCommand))] string newName;
		[ObservableProperty] string newRoster = NEW_ROSTER;
		[ObservableProperty] string message;

		/// <summary>Plantillas de jugadores que se pueden asociar al equipo (las del sistema no: son genéricas).</summary>
		public List<string> RosterChoices => new [] { NEW_ROSTER }.Concat (services.Teams.TemplatesNames.Where (n => !services.Teams.IsSystem (n))).ToList ();

		/// <summary>Se ha entrado en un equipo.</summary>
		public event Action<AnalyzedTeam> Entered;

		/// <summary>Se ha eliminado o renombrado un equipo (si es en el que se está, hay que salir o actualizar el nombre).</summary>
		public event Action<AnalyzedTeam, bool> Changed;

		/// <summary>Se ha creado una plantilla de jugadores (para que se vea en Plantillas y en Proyectos).</summary>
		public event Action RostersChanged;

		/// <summary>
		/// Partidos de versiones anteriores (sin equipo): van a un primer equipo con el nombre más usado como local.
		/// Si ya hay equipos, los partidos sin equipo (o de un equipo borrado) van al primero.
		/// </summary>
		void Migrate ()
		{
			var all = services.DB.GetAllProjects ();
			var orphans = all.Where (d => d.AnalyzedTeam == Guid.Empty || services.AnalyzedTeams.Get (d.AnalyzedTeam) == null).ToList ();
			if (orphans.Count == 0)
				return;
			var target = services.AnalyzedTeams.All.FirstOrDefault ();
			if (target == null) {
				var generic = new [] { "Local", "Visitante", "Equipo local", "Equipo visitante", "Home", "Away", "" };
				string name = orphans.Select (d => d.LocalName?.Trim () ?? "").Where (n => !generic.Contains (n))
					.GroupBy (n => n).OrderByDescending (g => g.Count ()).Select (g => g.Key).FirstOrDefault () ?? "Mi equipo";
				string roster = services.Teams.TemplatesNames.FirstOrDefault (n => !services.Teams.IsSystem (n));
				target = services.AnalyzedTeams.Add (name, roster);
			}
			foreach (var d in orphans) {
				try {
					services.DB.SetAnalyzedTeam (d.ProjectID, target.Id);
				} catch (Exception) {
					// Un proyecto dañado no impide abrir la app
				}
			}
		}

		public void Reload ()
		{
			var all = services.DB.GetAllProjects ();
			Cards.Clear ();
			foreach (var t in services.AnalyzedTeams.All) {
				var mine = all.Where (d => d.AnalyzedTeam == t.Id).ToList ();
				var seasons = mine.Select (d => d.Season).Where (s => !string.IsNullOrWhiteSpace (s)).Distinct ().OrderByDescending (s => s).ToList ();
				string summary = mine.Count == 0 ? "Sin partidos todavía" :
					mine.Count + (mine.Count == 1 ? " partido" : " partidos") +
					(seasons.Count > 0 ? " · " + string.Join (", ", seasons.Take (2)) : "") +
					" · último " + mine.Max (d => d.MatchDate).ToLocalTime ().ToString ("dd/MM/yyyy");
				Cards.Add (new TeamCard { Team = t, Matches = mine.Count, Summary = summary, Shield = ShieldOf (t) });
			}
			OnPropertyChanged (nameof (HasTeams));
			OnPropertyChanged (nameof (RosterChoices));
		}

		Avalonia.Media.Imaging.Bitmap ShieldOf (AnalyzedTeam t)
		{
			try {
				if (t.Roster == null || !services.Teams.TemplatesNames.Contains (t.Roster))
					return null;
				return Images.ToBitmap (services.Teams.Load (t.Roster)?.Shield);
			} catch (Exception) {
				return null;
			}
		}

		bool CanCreate => !string.IsNullOrWhiteSpace (NewName);

		[RelayCommand (CanExecute = nameof (CanCreate))]
		void Create ()
		{
			string name = NewName.Trim ();
			if (services.AnalyzedTeams.Exists (name)) {
				Message = "Ya hay un equipo llamado «" + name + "».";
				return;
			}
			string roster = NewRoster;
			try {
				if (roster == null || roster == NEW_ROSTER) {
					roster = name;
					for (int i = 2; services.Teams.TemplatesNames.Contains (roster); i++)
						roster = name + " " + i;
					var t = Team.DefaultTemplate (0);
					t.Name = roster;
					t.TeamName = name;
					t.Static = false;
					services.Teams.Save (t);
					RostersChanged?.Invoke ();
				}
				services.AnalyzedTeams.Add (name, roster);
			} catch (Exception ex) {
				Message = "No se pudo crear el equipo: " + ex.Message;
				return;
			}
			NewName = "";
			NewRoster = NEW_ROSTER;
			Message = null;
			Reload ();
		}

		[RelayCommand]
		void Enter (TeamCard card)
		{
			if (card != null)
				Entered?.Invoke (card.Team);
		}

		/// <summary>Cambia el nombre del equipo (no el de su plantilla de jugadores).</summary>
		public string Rename (TeamCard card, string name)
		{
			name = name?.Trim ();
			if (string.IsNullOrEmpty (name))
				return "Escriba un nombre.";
			if (!string.Equals (name, card.Team.Name, StringComparison.CurrentCultureIgnoreCase) && services.AnalyzedTeams.Exists (name))
				return "Ya hay un equipo llamado «" + name + "».";
			card.Team.Name = name;
			services.AnalyzedTeams.Update (card.Team);
			Changed?.Invoke (card.Team, false);
			Reload ();
			return null;
		}

		/// <summary>Solo se elimina un equipo sin partidos (sus partidos se eliminan antes, uno a uno, en Proyectos).</summary>
		[RelayCommand]
		void Delete (TeamCard card)
		{
			if (card == null)
				return;
			if (card.Matches > 0) {
				Message = "«" + card.Name + "» tiene " + card.Matches + (card.Matches == 1 ? " partido" : " partidos") +
					". Para eliminar el equipo, elimine antes sus partidos en Proyectos.";
				return;
			}
			if (!card.ConfirmDelete) {
				foreach (var c in Cards)
					c.ConfirmDelete = false;
				card.ConfirmDelete = true;
				return;
			}
			services.AnalyzedTeams.Remove (card.Team.Id);
			Changed?.Invoke (card.Team, true);
			Message = null;
			Reload ();
		}
	}
}
