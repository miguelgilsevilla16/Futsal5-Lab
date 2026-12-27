//
//  Copyright (C) 2026 Futsal5Lab contributors
//
//  This program is free software; you can redistribute it and/or modify
//  it under the terms of the GNU General Public License as published by
//  the Free Software Foundation; either version 3 of the License, or
//  (at your option) any later version.
//
using System;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Futsal5Lab.Core.Store;
using Futsal5Lab.Core.Store.Templates;

namespace Futsal5Lab.App.ViewModels
{
	/// <summary>Gestor de proyectos: listar, abrir, eliminar y crear a partir de un vídeo.</summary>
	public partial class ProjectsViewModel : ObservableObject
	{
		readonly AppServices services;
		readonly Func<string, MediaFile> discover;

		public event Action<Project> ProjectOpened;

		public ProjectsViewModel (AppServices services, Func<string, MediaFile> discover)
		{
			this.services = services;
			this.discover = discover;
			FixStaleScores ();
			Refresh ();
		}

		/// <summary>Partidos guardados antes de que la ficha llevara el resultado: la lista los mostraba 0-0 hasta abrirlos.
		/// Se corrigen una vez al arrancar (al guardar, la ficha toma los goles de la línea temporal).</summary>
		void FixStaleScores ()
		{
			foreach (var d in services.DB.GetAllProjects ().ToList ()) {
				try {
					var p = services.DB.GetProject (d.ProjectID);
					if (p?.Timeline == null)
						continue;
					if (d.LocalGoals != p.Timeline.Count (e => e.EventType?.Name == Lineups.GOAL_FOR) ||
						d.VisitorGoals != p.Timeline.Count (e => e.EventType?.Name == Lineups.GOAL_AGAINST))
						services.DB.UpdateProject (p);
				} catch (Exception) {
					// Un proyecto dañado no impide abrir la lista
				}
			}
		}

		public ObservableCollection<ProjectDescription> Projects { get; } = new ObservableCollection<ProjectDescription> ();

		[ObservableProperty]
		[NotifyCanExecuteChangedFor (nameof (OpenCommand), nameof (DeleteCommand), nameof (SaveMatchCommand))]
		[NotifyPropertyChangedFor (nameof (HasSelection))]
		ProjectDescription selected;

		/// <summary>Primer clic en Eliminar pide confirmación; el segundo elimina.</summary>
		[ObservableProperty] bool confirmDelete;

		[ObservableProperty] string error;

		public bool HasSelection => Selected != null;

		// Formulario de nuevo proyecto
		[ObservableProperty]
		[NotifyCanExecuteChangedFor (nameof (CreateCommand))]
		string videoPath;
		[ObservableProperty] string competition;
		[ObservableProperty] string season;
		[ObservableProperty] DateTime? matchDate = DateTime.Today;
		[ObservableProperty] string dashboard;
		[ObservableProperty] string homeTeam;
		/// <summary>Aviso al crear: la plantilla elegida no tiene jugadores.</summary>
		[ObservableProperty] string homeTeamWarning;
		partial void OnHomeTeamChanged (string value)
		{
			HomeTeamWarning = null;
			try {
				if (value != null && services.Teams.Load (value).List.Count == 0)
					HomeTeamWarning = "La plantilla «" + value + "» no tiene jugadores. Añádalos en «Plantillas» antes de crear el partido.";
			} catch (Exception ex) {
				Futsal5Lab.Core.Common.Log.Exception (ex);
			}
		}
		[ObservableProperty] string awayTeam;
		/// <summary>Qué contiene el vídeo: 0 = partido completo, 1 = solo 1ª parte, 2 = solo 2ª parte.</summary>
		[ObservableProperty]
		[NotifyPropertyChangedFor (nameof (IsPartial))]
		int videoPart;
		public bool IsPartial => VideoPart != 0;
		[ObservableProperty] decimal? periodMinutes = 20;
		/// <summary>Proyecto con la otra parte del partido (opcional).</summary>
		[ObservableProperty] PartnerOption newPartner;

		// Edición del proyecto seleccionado: parte, duración y unión con la otra parte
		[ObservableProperty] int editPart;
		[ObservableProperty] decimal? editMinutes = 20;
		[ObservableProperty] PartnerOption editPartner;
		[ObservableProperty] string editCompetition;
		[ObservableProperty] string editSeason;
		[ObservableProperty] string editMessage;

		public static string[] VideoParts { get; } = { "Partido completo", "Solo la 1ª parte", "Solo la 2ª parte" };

		/// <summary>Opción de la lista «otra parte del partido».</summary>
		public class PartnerOption
		{
			public Guid ID { get; set; }
			public string Name { get; set; }
			public override string ToString () => Name;
			public override bool Equals (object obj) => obj is PartnerOption o && o.ID == ID;
			public override int GetHashCode () => ID.GetHashCode ();
		}

		static readonly PartnerOption NONE = new PartnerOption { ID = Guid.Empty, Name = "(ninguno)" };

		/// <summary>Proyectos que pueden ser la otra parte (todos menos el seleccionado al editar).</summary>
		public List<PartnerOption> PartnerChoices (Guid except) =>
			new [] { NONE }.Concat (Projects.Where (p => p.ProjectID != except)
				.Select (p => new PartnerOption { ID = p.ProjectID, Name = p.Title + " · " + p.PartLabel })).ToList ();

		public List<PartnerOption> NewPartnerChoices => PartnerChoices (Guid.Empty);
		public List<PartnerOption> EditPartnerChoices => PartnerChoices (Selected?.ProjectID ?? Guid.Empty);

		static int Minutes (decimal? m) => m is decimal v && v >= 1 && v <= 60 ? (int)v : 20;

		/// <summary>
		/// Une el proyecto con la otra parte del partido (o lo separa si partnerId es vacío). Actualiza los dos proyectos
		/// y separa a quien estuviera unido antes. Si la otra parte no indicaba qué parte era, se le asigna la complementaria.
		/// </summary>
		void Link (Project p, Guid partnerId)
		{
			var old = p.Description.MatchPartner;
			if (old != Guid.Empty && old != partnerId)
				Update (old, o => { if (o.Description.MatchPartner == p.ID) o.Description.MatchPartner = Guid.Empty; });
			p.Description.MatchPartner = partnerId;
			if (partnerId == Guid.Empty)
				return;
			Update (partnerId, o => {
				var prev = o.Description.MatchPartner;
				if (prev != Guid.Empty && prev != p.ID)
					Update (prev, x => { if (x.Description.MatchPartner == o.ID) x.Description.MatchPartner = Guid.Empty; });
				o.Description.MatchPartner = p.ID;
				if (o.Description.VideoPart == 0 && p.Description.VideoPart != 0)
					o.Description.VideoPart = 3 - p.Description.VideoPart;
			});
		}

		void Update (Guid id, Action<Project> change)
		{
			try {
				var o = services.DB.GetProject (id);
				change (o);
				services.DB.UpdateProject (o);
			} catch (Exception) {
			}
		}

		partial void OnVideoPartChanged (int value) => OnPropertyChanged (nameof (NewPartnerChoices));

		public AppServices Services => services;

		/// <summary>Las plantillas han cambiado en los editores: refrescar los desplegables.</summary>
		public void TemplatesChanged ()
		{
			OnPropertyChanged (nameof (DashboardNames));
			OnPropertyChanged (nameof (TeamNames));
		}

		public string[] DashboardNames => services.Dashboards.TemplatesNames.ToArray ();

		public string[] TeamNames => services.Teams.TemplatesNames.ToArray ();

		public void Refresh ()
		{
			Projects.Clear ();
			// Solo los partidos del equipo en el que se ha entrado (sin equipo elegido, todos: pruebas y migración)
			foreach (var p in services.DB.GetAllProjects ().Where (d => ActiveTeam == null || d.AnalyzedTeam == ActiveTeam.Id)
				         .OrderByDescending (p => p.LastModified))
				Projects.Add (p);
			Dashboard = Dashboard ?? (DashboardNames.Contains (Futsal5Lab.App.Templates.FutsalTemplate.NAME) ?
				Futsal5Lab.App.Templates.FutsalTemplate.NAME : DashboardNames.FirstOrDefault ());
			OnPropertyChanged (nameof (NewPartnerChoices));
			OnPropertyChanged (nameof (EditPartnerChoices));
			// Local: el primer equipo propio (si hay); visitante: la plantilla genérica de visitante.
			// Antes se elegían por orden alfabético y un equipo propio desplazaba al visitante.
			var names = TeamNames;
			var own = names.Where (n => !services.Teams.IsSystem (n)).ToList ();
			// Dentro de un equipo: su plantilla; si aún no tiene, la genérica (no la de otro equipo)
			OnHomeTeamChanged (HomeTeam); // puede haberse rellenado desde la última vez
			HomeTeam = HomeTeam ?? (ActiveTeam?.Roster != null && names.Contains (ActiveTeam.Roster) ? ActiveTeam.Roster : null)
				?? (ActiveTeam != null ? names.FirstOrDefault (n => services.Teams.IsSystem (n) && !n.Contains ("visitante", StringComparison.OrdinalIgnoreCase)) : null)
				?? own.FirstOrDefault () ?? names.FirstOrDefault ();
			AwayTeam = AwayTeam ?? names.Where (n => n != HomeTeam && services.Teams.IsSystem (n))
				.OrderByDescending (n => n.Contains ("visitante", StringComparison.OrdinalIgnoreCase)).FirstOrDefault ()
				?? names.FirstOrDefault (n => n != HomeTeam) ?? HomeTeam;
		}

		/// <summary>Proyecto con la otra parte del mismo partido, o null si no hay o no se puede abrir.</summary>
		public Project Partner (Project p)
		{
			var id = p?.Description?.MatchPartner ?? Guid.Empty;
			if (id == Guid.Empty || id == p.ID)
				return null;
			try {
				return services.DB.GetProject (id);
			} catch (Exception) {
				return null;
			}
		}

		/// <summary>Guarda los cambios del proyecto abierto en la base de datos.</summary>
		/// <summary>Se lanza tras guardar un proyecto en disco (para el aviso «Guardado» de la barra de estado).</summary>
		public event Action Saved;

		/// <summary>Se lanza al eliminar un proyecto (si estaba abierto hay que cerrarlo).</summary>
		public event Action<Guid> ProjectDeleted;

		public void Save (Project p)
		{
			services.DB.UpdateProject (p);
			Saved?.Invoke ();
		}

		partial void OnSelectedChanged (ProjectDescription value)
		{
			OnPropertyChanged (nameof (SelectedVideoMissing));
			ConfirmDelete = false;
			EditMessage = null;
			OnPropertyChanged (nameof (EditPartnerChoices));
			if (value == null)
				return;
			EditPart = value.VideoPart;
			EditCompetition = value.Competition;
			EditSeason = value.Season;
			EditMinutes = value.PeriodMinutes > 0 ? value.PeriodMinutes : 20;
			EditPartner = EditPartnerChoices.FirstOrDefault (o => o.ID == value.MatchPartner) ?? NONE;
		}

		/// <summary>Guarda la parte, la duración, la competición, la temporada y la unión con la otra parte del proyecto seleccionado.</summary>
		[RelayCommand (CanExecute = nameof (HasSelection))]
		void SaveMatch ()
		{
			Error = null;
			try {
				var id = Selected.ProjectID;
				var p = services.DB.GetProject (id);
				p.Description.VideoPart = Math.Clamp (EditPart, 0, 2);
				p.Description.PeriodMinutes = Minutes (EditMinutes);
				p.Description.Competition = EditCompetition?.Trim ();
				p.Description.Season = EditSeason?.Trim ();
				Link (p, EditPartner?.ID ?? Guid.Empty);
				services.DB.UpdateProject (p);
				Refresh ();
				Selected = Projects.FirstOrDefault (x => x.ProjectID == id);
				EditMessage = "Guardado. Vuelve a abrir el proyecto para ver los cambios.";
			} catch (Exception ex) {
				Error = "No se pudo guardar: " + ex.Message;
			}
		}

		// --- Exportar e importar partidos, y volver a enlazar el vídeo ---

		/// <summary>Equipo analizado en el que se ha entrado («Mis equipos»): la lista, la temporada y los partidos nuevos son suyos.</summary>
		public Futsal5Lab.App.Storage.AnalyzedTeam ActiveTeam { get; private set; }

		/// <summary>Entra en un equipo: lista solo sus partidos y propone su plantilla como local.</summary>
		public void EnterTeam (Futsal5Lab.App.Storage.AnalyzedTeam team)
		{
			ActiveTeam = team;
			HomeTeam = null;
			Selected = null;
			ListMessage = null;
			Refresh ();
			OnPropertyChanged (nameof (ActiveTeam));
		}

		/// <summary>Versión bajo el logo de la pantalla de proyectos.</summary>
		public string VersionLine => "Futsal5 Lab " + AppInfo.VersionText + " · Análisis de fútbol sala";

		/// <summary>Extensión de un partido exportado (el mismo JSON que se guarda, sin el vídeo).</summary>
		public const string EXPORT_EXT = ".f5l";

		/// <summary>Avisos de las acciones de la lista (exportar, importar, vídeo).</summary>
		[ObservableProperty] string listMessage;

		/// <summary>Vídeo del proyecto seleccionado, o null.</summary>
		public string SelectedVideo => Selected?.FileSet?.FirstOrDefault ()?.FilePath;

		/// <summary>El vídeo del proyecto seleccionado no está en su sitio (se ha movido o el partido viene de otro ordenador).</summary>
		public bool SelectedVideoMissing => Selected != null && !VideoExists (SelectedVideo ?? "");

		/// <summary>Comprueba si un vídeo existe (las pruebas con vídeos ficticios lo sustituyen).</summary>
		public static Func<string, bool> VideoExists = System.IO.File.Exists;

		/// <summary>Nombre de fichero propuesto al exportar el partido seleccionado.</summary>
		public string ExportFileName => Selected == null ? "partido" + EXPORT_EXT :
			string.Concat (((Selected.LocalName ?? "Local") + " - " + (Selected.VisitorName ?? "Visitante") + " " +
				Selected.MatchDate.ToLocalTime ().ToString ("yyyy-MM-dd")).Split (System.IO.Path.GetInvalidFileNameChars ())) + EXPORT_EXT;

		/// <summary>Guarda el partido seleccionado en un fichero para llevarlo a otro ordenador (sin el vídeo).</summary>
		public void ExportTo (string path)
		{
			try {
				var p = services.DB.GetProject (Selected.ProjectID);
				Futsal5Lab.Core.Common.Serializer.Save (p, path);
				ListMessage = "Exportado a «" + System.IO.Path.GetFileName (path) + "». El vídeo no va dentro: cópielo aparte.";
			} catch (Exception ex) {
				ListMessage = "No se pudo exportar: " + ex.Message;
			}
		}

		/// <summary>Añade un partido exportado (.f5l) o un proyecto de LongoMatch 1.1 (.lgm). Si ya existe, entra como copia.
		/// Si su vídeo no está, se busca uno con el mismo nombre junto al fichero importado.</summary>
		public void ImportFrom (string path)
		{
			Project p;
			try {
				p = Futsal5Lab.Core.Common.Serializer.Load<Project> (path);
			} catch (Exception) {
				p = null;
			}
			if (p?.Description == null) {
				ListMessage = "«" + System.IO.Path.GetFileName (path) + "» no es un partido válido.";
				return;
			}
			bool copy = services.DB.GetAllProjects ().Any (d => d.ProjectID == p.ID);
			if (copy || p.ID == Guid.Empty) {
				p.ID = Guid.NewGuid ();
				p.Description.ID = p.ID;
			}
			// La copia se distingue del original en la lista (antes salían iguales y era fácil borrar el que no era)
			if (copy)
				p.Description.Competition = ((p.Description.Competition ?? "") + " (copia)").Trim ();
			p.Description.ProjectID = p.ID;
			// Entra en el equipo en el que se está
			p.Description.AnalyzedTeam = ActiveTeam?.Id ?? Guid.Empty;
			if (p.Description.MatchPartner != Guid.Empty && !services.DB.GetAllProjects ().Any (d => d.ProjectID == p.Description.MatchPartner))
				p.Description.MatchPartner = Guid.Empty;
			var file = p.Description.FileSet?.FirstOrDefault ();
			if (file != null && !VideoExists (file.FilePath ?? "")) {
				string beside = System.IO.Path.Combine (System.IO.Path.GetDirectoryName (System.IO.Path.GetFullPath (path)) ?? "",
					System.IO.Path.GetFileName ((file.FilePath ?? "").Replace ('\\', '/')));
				if (System.IO.File.Exists (beside))
					file.FilePath = beside;
			}
			try {
				services.DB.AddProject (p);
			} catch (Exception ex) {
				ListMessage = "No se pudo importar: " + ex.Message;
				return;
			}
			Refresh ();
			Selected = Projects.FirstOrDefault (x => x.ProjectID == p.ID);
			ListMessage = "Importado" + (copy ? " como copia (ya tenía ese partido)" : "") + "." +
				(SelectedVideoMissing ? " No se encuentra su vídeo: elíjalo con «Buscar vídeo…»." : "");
		}

		/// <summary>Cambia el vídeo del proyecto seleccionado (vídeo movido o partido importado).</summary>
		public void Relink (string video)
		{
			try {
				var id = Selected.ProjectID;
				var p = services.DB.GetProject (id);
				var file = p.Description.FileSet?.FirstOrDefault ();
				if (file == null) {
					ListMessage = "Este proyecto no tiene vídeo que cambiar.";
					return;
				}
				file.FilePath = video;
				services.DB.UpdateProject (p);
				Refresh ();
				Selected = Projects.FirstOrDefault (x => x.ProjectID == id);
				ListMessage = "Vídeo cambiado a «" + System.IO.Path.GetFileName (video) + "».";
			} catch (Exception ex) {
				ListMessage = "No se pudo cambiar el vídeo: " + ex.Message;
			}
		}

		[RelayCommand (CanExecute = nameof (HasSelection))]
		void Open ()
		{
			Error = null;
			if (SelectedVideoMissing) {
				ListMessage = "No se encuentra el vídeo «" + System.IO.Path.GetFileName (SelectedVideo ?? "") + "». Elíjalo con «Buscar vídeo…».";
				return;
			}
			try {
				ProjectOpened?.Invoke (services.DB.GetProject (Selected.ProjectID));
			} catch (Exception ex) {
				Error = ex.Message;
			}
		}

		[RelayCommand (CanExecute = nameof (HasSelection))]
		void Delete ()
		{
			if (!ConfirmDelete) {
				ConfirmDelete = true;
				return;
			}
			var id = Selected.ProjectID;
			services.DB.RemoveProject (id);
			ProjectDeleted?.Invoke (id);
			ListMessage = null;
			ConfirmDelete = false;
			Selected = null;
			Refresh ();
		}

		bool CanCreate () => !string.IsNullOrWhiteSpace (VideoPath);

		/// <summary>Dónde se analiza el vídeo. Fuera del hilo de la interfaz para que no se congele;
		/// las pruebas lo cambian por una ejecución inmediata.</summary>
		public static Func<Func<MediaFile>, Task<MediaFile>> Background = f => Task.Run (f);

		[ObservableProperty] string busy;

		[RelayCommand (CanExecute = nameof (CanCreate))]
		async Task Create ()
		{
			Error = null;
			string path = VideoPath;
			try {
				Busy = "Analizando el vídeo… puede tardar unos segundos.";
				MediaFile file = await Background (() => discover (path));
				Busy = null;
				file.Name = "Cámara principal";
				Team home = services.Teams.Load (HomeTeam), away = services.Teams.Load (AwayTeam);
				var project = new Project {
					Description = new ProjectDescription {
						Competition = Competition, Season = Season, MatchDate = MatchDate ?? DateTime.Today,
						VideoPart = Math.Clamp (VideoPart, 0, 2), PeriodMinutes = Minutes (PeriodMinutes),
						LocalName = home.TeamName, VisitorName = away.TeamName,
						FileSet = new MediaFileSet { file },
						AnalyzedTeam = ActiveTeam?.Id ?? Guid.Empty
					},
					Dashboard = services.Dashboards.Load (Dashboard),
					LocalTeamTemplate = home,
					VisitorTeamTemplate = away
				};
				services.DB.AddProject (project);
				// El equipo sin plantilla propia se queda con la que se ha elegido como local
				if (ActiveTeam != null && ActiveTeam.Roster == null && !services.Teams.IsSystem (HomeTeam)) {
					ActiveTeam.Roster = HomeTeam;
					services.AnalyzedTeams.Update (ActiveTeam);
				}
				if (NewPartner != null && NewPartner.ID != Guid.Empty) {
					Link (project, NewPartner.ID);
					services.DB.UpdateProject (project);
				}
				NewPartner = NONE;
				VideoPath = null;
				Refresh ();
				ProjectOpened?.Invoke (project);
			} catch (Exception ex) {
				Error = "No se pudo crear el proyecto: " + ex.Message;
			} finally {
				Busy = null;
			}
		}
	}
}
