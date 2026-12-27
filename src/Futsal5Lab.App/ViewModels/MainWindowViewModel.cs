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
using System.Linq;
using Futsal5Lab.Core.Store;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Futsal5Lab.App.ViewModels;

namespace Futsal5Lab.App.ViewModels
{
	/// <summary>Fila de la ventana de atajos: tecla y acción.</summary>
	public record ShortcutRow (string Key, string Action);

	/// <summary>Paso de la guía para preparar el partido.</summary>
	public record SetupStep (int Number, string Text, string Tip, bool Done, System.Windows.Input.ICommand Go)
	{
		public string Label => (Done ? "✓ " : Number + ". ") + Text;
		public bool Pending => !Done;
	}

	public enum Section
	{
		MyTeams,
		Projects,
		Analysis,
		Dashboards,
		Teams,
		Statistics,
		Season
	}

	/// <summary>
	/// Estado de la ventana principal: sección activa, paneles visibles y proyecto abierto.
	/// Sin datos ficticios: si no hay proyecto, la interfaz lo muestra como tal.
	/// </summary>
	public partial class MainWindowViewModel : ObservableObject
	{
		public MainWindowViewModel () : this (null)
		{
		}

		public MainWindowViewModel (ProjectsViewModel projects, PlayerViewModel player = null)
		{
			Player = player;
			Projects = projects;
			Search = new SearchViewModel (SearchItems);
			Prefs = PreferencesViewModel.Load (projects?.Services?.BaseDir);
			if (Prefs.DataDir != null)
				Backups = new BackupViewModel (Prefs);
			if (projects?.Services != null) {
				Dashboards = new DashboardEditorViewModel (projects.Services);
				Teams = new TeamEditorViewModel (projects.Services);
				projects.Saved += () => SavedNotice = "✓ Guardado " + Now ().ToString ("HH:mm");
				Dashboards.Changed += projects.TemplatesChanged;
				Teams.Changed += projects.TemplatesChanged;
				Season = new SeasonViewModel (projects);
				MyTeams = new MyTeamsViewModel (projects.Services);
				MyTeams.Entered += EnterTeam;
				MyTeams.Changed += (team, deleted) => {
					if (Projects.ActiveTeam?.Id != team.Id)
						return;
					if (deleted) {
						// Se ha eliminado el equipo en el que se estaba: no queda ninguno elegido
						CloseProject ();
						Projects.EnterTeam (null);
					}
					OnPropertyChanged (nameof (ActiveTeamName));
					OnPropertyChanged (nameof (HasActiveTeam));
				};
				MyTeams.RostersChanged += () => {
					Teams.ReloadNames ();
					projects.TemplatesChanged ();
				};
			}
			if (projects != null) {
				projects.ProjectOpened += OnProjectOpened;
				projects.ProjectDeleted += id => {
					if (Project?.ID == id)
						CloseProject ();
				};
			}
		}

		public ProjectsViewModel Projects { get; }

		/// <summary>«Mis equipos»: los equipos analizados y la entrada a cada uno.</summary>
		public MyTeamsViewModel MyTeams { get; }

		/// <summary>La app real exige entrar en un equipo antes de ver el resto (las pruebas antiguas navegan sin equipo).</summary>
		public bool RequireTeam { get; set; }

		/// <summary>Nombre del equipo en el que se ha entrado (botón de la barra superior para cambiar).</summary>
		public string ActiveTeamName => Projects?.ActiveTeam?.Name;

		public bool HasActiveTeam => Projects?.ActiveTeam != null;

		/// <summary>Pestañas visibles: no en «Mis equipos».</summary>
		public bool ShowTabs => Section != Section.MyTeams;

		/// <summary>Entra en un equipo: Proyectos, Estadísticas y Temporada pasan a ser solo suyos.</summary>
		void EnterTeam (Futsal5Lab.App.Storage.AnalyzedTeam team)
		{
			if (Project != null && Project.Description?.AnalyzedTeam != team.Id)
				CloseProject ();
			Projects.EnterTeam (team);
			Season?.Reload ();
			OnPropertyChanged (nameof (ActiveTeamName));
			OnPropertyChanged (nameof (HasActiveTeam));
			Section = Section.Projects;
		}

		public DashboardEditorViewModel Dashboards { get; }

		public SearchViewModel Search { get; }

		/// <summary>Abre un lector de fotogramas del vídeo (null en pruebas: no se busca el marcador).</summary>
		public Func<string, Futsal5Lab.App.Scoreboard.IFrameSource> FrameSourceFactory { get; set; }

		[ObservableProperty] ScoreboardSetupViewModel setup;

		public PreferencesViewModel Prefs { get; }
		public BackupViewModel Backups { get; }

		[RelayCommand]
		void OpenSearch () => Search.Open ();

		IEnumerable<SearchResult> SearchItems ()
		{
			foreach (var (sec, name) in new[] { (Section.Projects, "Proyectos"), (Section.Analysis, "Análisis"), (Section.Dashboards, "Paneles de etiquetado"),
				(Section.Teams, "Plantillas"), (Section.Statistics, "Estadísticas"), (Section.Season, "Temporada") })
				yield return new SearchResult { Title = "Ir a " + name, Detail = "sección", Go = () => Section = sec };
			if (CanUndo)
				yield return new SearchResult { Title = "Deshacer", Detail = "Ctrl+Z", Go = () => UndoCommand.Execute (null) };
			if (CanRedo)
				yield return new SearchResult { Title = "Rehacer", Detail = "Ctrl+Y", Go = () => RedoCommand.Execute (null) };
			if (Project == null)
				yield break;
			foreach (var e in Project.Timeline.Where (x => !(x is StatEvent)).OrderBy (x => x.Start.MSeconds)) {
				var ev = e;
				string players = e.Players?.Count > 0 ? " · " + string.Join (", ", e.Players.Select (pl => (pl.Number + " " + pl.Name).Trim ())) : "";
				var mt = MatchTime.At (Project, (e.EventTime ?? e.Start).MSeconds);
				string when = mt == null ? "vídeo " + StatRow.Fmt (e.Start.MSeconds) : "min " + MatchTime.Minute (Project, e) + " · " + mt.Period + "ª parte";
				yield return new SearchResult { Title = e.EventType.Name + players, Detail = when,
					Go = () => {
						Section = Section.Analysis;
						if (Timeline != null)
							Timeline.Selected = ev;
						if (Player != null)
							Player.Position = ev.Start.MSeconds;
					} };
			}
		}

		public TeamEditorViewModel Teams { get; }

		/// <summary>Estadísticas agregadas de una temporada (null sin gestor de proyectos).</summary>
		public SeasonViewModel Season { get; private set; }

		public PlayerViewModel Player { get; }

		[ObservableProperty] Futsal5Lab.Core.Store.Project project;

		[ObservableProperty] TaggingViewModel tagging;

		[ObservableProperty] TimelineViewModel timeline;

		[ObservableProperty] StatisticsViewModel statistics;
		[ObservableProperty] PlayersViewModel players;
		[ObservableProperty] ZoneViewModel zone;
		[ObservableProperty] ClipExportViewModel clipExport;
		[ObservableProperty] PlaylistsViewModel playlists;
		[ObservableProperty] SketchPlaybackViewModel sketchPlayback;
		[ObservableProperty] PeriodsViewModel periods;
		[ObservableProperty] MatchClockViewModel clock;
		[ObservableProperty] DrawingViewModel drawing;

		/// <summary>Ventana «Atajos de teclado» abierta.</summary>
		[ObservableProperty] bool shortcutsOpen;

		[RelayCommand]
		void ToggleShortcuts () => ShortcutsOpen = !ShortcutsOpen;

		/// <summary>Atajos generales de la aplicación (tecla, qué hace).</summary>
		public static List<ShortcutRow> GeneralShortcuts { get; } = new () {
			new ("Espacio", "Reproducir o pausar"), new ("← / →", "Fotograma anterior o siguiente"),
			new ("Mayús+← / Mayús+→", "Retroceder o avanzar 5 segundos"), new ("Intro", "Reproducir el evento seleccionado"),
			new ("Supr", "Borrar el evento seleccionado"), new ("Ctrl+Z / Ctrl+Y", "Deshacer o rehacer"),
			new ("Ctrl+P", "Parar o reanudar el reloj del partido"), new ("Ctrl+K", "Buscar eventos, jugadores y secciones"),
			new ("Ctrl+1 … Ctrl+6", "Proyectos, Análisis, Paneles, Equipos, Estadísticas, Temporada"),
			new ("F1 / F3 / F4", "Mostrar u ocultar el panel izquierdo, el derecho y la línea temporal"),
			new ("M", "Silenciar o activar el sonido"), new ("Esc", "Cerrar la ventana del campo"),
		};

		/// <summary>Teclas de los eventos del panel del partido abierto (las que tienen tecla).</summary>
		public List<ShortcutRow> EventShortcuts => Tagging?.Buttons.Where (b => b.Key != "").Select (b => new ShortcutRow (b.KeyText, b.Name)).ToList ()
			?? new List<ShortcutRow> ();

		partial void OnTaggingChanged (TaggingViewModel value) => OnPropertyChanged (nameof (EventShortcuts));

		// ---- Acerca de, errores y versiones nuevas (barra de estado y preferencias) ----

		public string AboutText => "Futsal5 Lab " + AppInfo.VersionText + " · Licencia GPL v3 o posterior. Basado en LongoMatch 1.1.1 (GPL).";

		/// <summary>Aviso de error: la app sigue abierta y el detalle queda en el registro.</summary>
		[ObservableProperty] string errorNotice;
		/// <summary>Aviso de versión nueva publicada.</summary>
		[ObservableProperty] string updateNotice;

		/// <summary>«✓ Guardado HH:MM»: cada cambio del partido abierto se guarda solo; esto lo confirma.</summary>
		[ObservableProperty] string savedNotice;

		/// <summary>Hora del aviso (las pruebas la fijan).</summary>
		public Func<DateTime> Now { get; set; } = () => DateTime.Now;
		ReleaseInfo update;

		/// <summary>Descarga de la actualización en curso (el botón se desactiva).</summary>
		[ObservableProperty] bool updating;
		/// <summary>«Actualizar» en la app instalada; «Descargar» en la portable (abre la página).</summary>
		[ObservableProperty] string updateAction = "Descargar";

		public void ReportError (Exception ex)
		{
			ErrorNotice = "Ha ocurrido un error" + (ex == null ? "" : " (" + ex.Message + ")") +
				". El trabajo guardado no se pierde. Si se repite, envía el registro de errores.";
		}

		/// <summary>La sesión anterior terminó por un error (lo detecta Program al arrancar).</summary>
		public void ReportPreviousCrash () =>
			ErrorNotice = "La última vez la app se cerró por un error. Si vuelve a pasar, envía el registro de errores.";

		[RelayCommand]
		void DismissError () => ErrorNotice = null;

		[RelayCommand]
		void OpenLogFolder ()
		{
			System.IO.Directory.CreateDirectory (AppInfo.LogDir);
			AppInfo.Open (AppInfo.LogDir);
		}

		[RelayCommand]
		void SendSuggestion () => AppInfo.Open (AppInfo.SuggestionsUrl);

		[RelayCommand]
		void OpenLink (string target)
		{
			if (string.IsNullOrEmpty (target))
				return;
			AppInfo.Open (target.StartsWith ("http") ? target : AppInfo.Bundled (target));
		}

		/// <summary>Busca una versión nueva (si la preferencia lo permite). Sin red no dice nada.</summary>
		public async System.Threading.Tasks.Task CheckForUpdates ()
		{
			if (!Prefs.CheckUpdates)
				return;
			string json = await AppInfo.FetchLatest ();
			var newer = json == null ? null : Updater.Parse (json, AppInfo.Current);
			if (newer != null) {
				update = newer;
				UpdateAction = Updater.CanAutoUpdate (newer) ? "Actualizar" : "Descargar";
				UpdateNotice = "Hay una versión nueva: " + newer.Version;
			}
		}

		/// <summary>App instalada: descarga, comprueba, lanza el instalador y cierra. Portable: abre la página de descarga.</summary>
		[RelayCommand]
		async System.Threading.Tasks.Task OpenUpdate ()
		{
			if (Updating)
				return;
			if (!Updater.CanAutoUpdate (update)) {
				AppInfo.Open (update?.Url ?? AppInfo.RELEASES_URL);
				UpdateNotice = null;
				return;
			}
			Updating = true;
			try {
				var progress = new Progress<double> (p => {
					if (Updating)
						UpdateNotice = "Descargando la versión " + update.Version + "… " + (int)(p * 100) + " %";
				});
				string installer = await Updater.Download (update, progress);
				Updating = false;
				if (Updater.Launch (Updater.StartInfo (installer, AppContext.BaseDirectory, Environment.ProcessId)))
					Updater.Shutdown ();
				else
					UpdateNotice = "Actualización cancelada: Windows necesita tu permiso para instalar la " + update.Version;
			} catch (Exception ex) {
				Futsal5Lab.Core.Common.Log.Exception (ex);
				Updating = false;
				UpdateNotice = "No se ha podido actualizar: " + ex.Message;
			}
		}

		[RelayCommand]
		void DismissUpdate () => UpdateNotice = null;

		/// <summary>Aviso breve tras etiquetar: categoría y minuto, con «Deshacer» al lado (barra de estado).</summary>
		[ObservableProperty] string toast;
		int toastId;

		void ShowToast (TimelineEvent e)
		{
			if (e == null)
				return;
			string minute = MatchTime.Minute (Project, e);
			Toast = "✓ " + e.EventType.Name + " · " + (minute != "" ? "min " + minute : "vídeo " + StatRow.Fmt ((e.EventTime ?? e.Start).MSeconds));
			int id = ++toastId;
			// Se oculta a los 5 s si no ha llegado otro aviso entretanto
			Avalonia.Threading.DispatcherTimer.RunOnce (() => {
				if (id == toastId)
					Toast = null;
			}, TimeSpan.FromSeconds (5));
		}

		/// <summary>Pasos para preparar el partido (marcador, inicio de la parte, quinteto inicial).</summary>
		[ObservableProperty] List<SetupStep> setupSteps = new ();
		/// <summary>La guía se ve mientras falte algún paso y no se haya ocultado.</summary>
		[ObservableProperty] bool setupVisible;
		[ObservableProperty] bool setupDismissed;

		partial void OnSetupDismissedChanged (bool value) => UpdateSetup ();

		[RelayCommand]
		void DismissSetup () => SetupDismissed = true;

		/// <summary>Recalcula los pasos de preparación; cada paso pendiente lleva a su botón.</summary>
		public void UpdateSetup ()
		{
			var p = Project;
			if (p == null || Setup == null || Periods == null || Players == null) {
				SetupVisible = false;
				return;
			}
			var first = Periods.Items.FirstOrDefault ();
			SetupSteps = new List<SetupStep> {
				new (1, "Marcador", "Buscar el reloj del pabellón o indicar que no hay crono", !Setup.NeedsSetup, Setup.RedoCommand),
				new (2, first == null ? "Inicio de la parte" : "Inicio de la " + PeriodsViewModel.Title (first.Name),
					"Ponga el vídeo en el saque y pulse aquí", p.Periods?.Any (x => x.Nodes?.FirstOrDefault ()?.Start != null) == true, first?.Mark),
				new (3, "Quinteto inicial", "Elija los 5 que empiezan en pista", Lineups.Changes (p, false).Any (),
					new RelayCommand (() => Players.Expanded = true)),
			};
			SetupVisible = !SetupDismissed && SetupSteps.Any (x => !x.Done);
		}

		/// <summary>Ficha del partido abierto para el panel «Proyecto» (null sin proyecto).</summary>
		[ObservableProperty] string projectSummary;

		static string Partes (int part) => part == 1 ? "Solo la 1ª parte" : part == 2 ? "Solo la 2ª parte" : "Partido completo";

		public static string Summary (ProjectDescription d)
		{
			string Or (string v, string empty) => string.IsNullOrWhiteSpace (v) ? empty : v.Trim ();
			var file = d.FileSet?.FirstOrDefault ()?.FilePath;
			return "Vídeo: " + (file == null ? "—" : System.IO.Path.GetFileName (file))
				+ "\nFecha: " + d.MatchDate.ToLocalTime ().ToString ("dd/MM/yyyy") // MatchDate se guarda en UTC
				+ "\nEl vídeo es: " + Partes (d.VideoPart)
				+ "\nCompetición: " + Or (d.Competition, "—")
				+ "\nTemporada: " + Or (d.Season, "sin rellenar (se edita en Proyectos)");
		}

		/// <summary>Guarda lo pendiente en los editores de plantillas (al salir de la sección o cerrar).</summary>
		string templateError;

		public void SavePendingTemplates ()
		{
			// El mensaje del editor solo se ve en su pantalla: si no se ha podido guardar, se dice donde se vaya
			string err = Teams?.SavePending ();
			if (err != null)
				err = "La plantilla «" + Teams.SelectedName + "» no se ha guardado: " + err;
			string err2 = Dashboards?.SavePending ();
			if (err2 != null)
				err = "El panel «" + Dashboards.SelectedName + "» no se ha guardado: " + err2;
			if (err != null) {
				ErrorNotice = templateError = err + " Corríjalo y pulse «Guardar».";
			} else if (templateError != null) {
				if (ErrorNotice == templateError)
					ErrorNotice = null;
				templateError = null;
			}
		}

		partial void OnSectionChanging (Section value) => SavePendingTemplates ();


		bool closeWarned;

		/// <summary>Al cerrar: si una plantilla tiene cambios que no se pueden guardar, la muestra con el aviso
		/// y no cierra; un segundo intento cierra y los descarta.</summary>
		public bool HoldCloseForPendingTemplates ()
		{
			if (closeWarned)
				return false;
			foreach (var (ed, sec) in new (TemplateEditorViewModel, Section) [] { (Teams, Section.Teams), (Dashboards, Section.Dashboards) }) {
				if (ed?.SavePending () != null) {
					closeWarned = true;
					Section = sec;
					ed.Message += " Corríjalo y guarde, o vuelva a cerrar para descartar los cambios.";
					return true;
				}
			}
			return false;
		}

		partial void OnSectionChanged (Section value)
		{
			if (value == Section.Statistics)
				Statistics?.Refresh ();
			if (value == Section.Season)
				Season?.Reload ();
			// La lista muestra el resultado guardado: se relee al volver, manteniendo el partido elegido
			if (value == Section.Projects && Projects != null) {
				var id = Projects.Selected?.ProjectID;
				Projects.Refresh ();
				if (id != null)
					Projects.Selected = Projects.Projects.FirstOrDefault (x => x.ProjectID == id);
			}
		}

		/// <summary>Fotograma del vídeo del partido en el instante indicado, o null si no se puede leer.</summary>
		SkiaSharp.SKBitmap FrameAt (Futsal5Lab.Core.Store.Project p, int ms, bool full = false)
		{
			var path = p.Description.FileSet.FirstOrDefault ()?.FilePath;
			if (FrameSourceFactory == null || path == null)
				return null;
			using var src = FrameSourceFactory (path);
			return full && src is Futsal5Lab.App.Scoreboard.GstFrameSource g ? g.GetFullFrame (ms) : src.GetFrame (ms);
		}

		/// <summary>Cierra el proyecto abierto (al eliminarlo: antes seguía abierto y cada cambio lo volvía a guardar).</summary>
		void CloseProject ()
		{
			Player?.Close ();
			Setup?.CancelCommand.Execute (null);
			Setup?.CancelScanCommand.Execute (null);
			Project = null;
			Tagging = null;
			Timeline = null;
			Statistics = null;
			Players = null;
			Zone = null;
			ClipExport = null;
			DetachPlayback ();
			Periods = null;
			Clock = null;
			Setup = null;
			Drawing = null;
			undo.Clear ();
			redo.Clear ();
			ProjectName = null;
			ProjectSummary = null;
			SavedNotice = null;
			UpdateSetup ();
		}

		void DetachPlayback ()
		{
			SketchPlayback?.Detach ();
			SketchPlayback = null;
			Playlists?.Detach ();
			Playlists = null;
		}

		void OnProjectOpened (Futsal5Lab.Core.Store.Project p)
		{
			DetachPlayback ();
			Project = p;
			// Partidos creados antes de existir las tarjetas: se añaden a su panel de fútbol sala
			// Partidos creados antes de guardar el resultado en la ficha (la lista mostraba 0-0): se guarda al abrirlos
			bool staleScore = p.Timeline != null && p.Description != null &&
				(p.Description.LocalGoals != p.Timeline.Count (e => e.EventType?.Name == Lineups.GOAL_FOR) ||
				 p.Description.VisitorGoals != p.Timeline.Count (e => e.EventType?.Name == Lineups.GOAL_AGAINST));
			if (Futsal5Lab.App.Templates.FutsalTemplate.AddMissingDiscipline (p.Dashboard) > 0 || staleScore)
				Projects?.Save (p);
			Tagging = new TaggingViewModel (p, () => new Futsal5Lab.Core.Store.Time ((int)(Player?.Position ?? 0)), Projects.Save);
			Timeline = new TimelineViewModel (p, Tagging.Buttons, Projects.Save);
			Timeline.Zoom = Prefs.DefaultZoom;
			Tagging.EventAdded += (t, ms) => {
				if (Prefs.PauseOnTag && Player?.Playing == true)
					Player.PlayPauseCommand.Execute (null);
			};
			Tagging.EventAdded += Timeline.Added;
			Tagging.EventAdded += (t, ms) => ShowToast (Tagging.LastAdded);
			Tagging.EventAdded += (t, ms) => {
				var ev = Tagging.LastAdded;
				Push ("Crear " + ev.EventType.Name, () => p.RemoveEvents (new List<TimelineEvent> { ev }), () => p.Timeline.Add (ev));
			};
			undo.Clear ();
			redo.Clear ();
			Statistics = new StatisticsViewModel (p, Tagging.Buttons, Projects?.Partner (p));
			Statistics.GoTo += (proj, ev) => {
				// Solo las jugadas del partido abierto (con «partido completo», las de la otra parte se ven al abrirla)
				if (proj != Project)
					return;
				Section = Section.Analysis;
				if (Timeline != null)
					Timeline.Selected = ev;
				if (Player != null)
					Player.Position = ev.Start.MSeconds;
			};
			Players = new PlayersViewModel (p, () => Timeline?.Selected ?? Tagging?.LastAdded, () => {
				Projects.Save (p);
				Timeline.Refresh ();
				UpdateSetup ();
			}, () => (int)(Player?.Position ?? 0), Push) {
				RosterSource = () => Projects.Services.Teams.TemplatesNames,
				LoadRoster = n => Projects.Services.Teams.Load (n)
			};
			Players.RosterChanged += () => {
				Clock?.TeamsChanged ();
				Statistics?.Refresh ();
				Projects.Refresh ();
			};
			Zone = new ZoneViewModel (p, () => Timeline?.Selected ?? Tagging?.LastAdded, () => Projects.Save (p));
			ClipExport = new ClipExportViewModel (p, () => Projects.Save (p),
				FrameSourceFactory == null ? null : ms => FrameAt (p, ms, full: true));
			Playlists = new PlaylistsViewModel (p, Player, () => Timeline?.Selected, () => Projects.Save (p));
			var pls = Playlists;
			ClipExport.PropertyChanged += (s, e) => {
				if (e.PropertyName == nameof (ClipExportViewModel.SavedPlaylists))
					pls.Refresh ();
			};
			Statistics.AddToList += (proj, ev) => {
				if (proj == Project && Playlists.Add (ev))
					Status = Playlists.Message;
			};
			if (Player != null)
				SketchPlayback = new SketchPlaybackViewModel (p, Player, ms => FrameAt (p, ms), () => Prefs.ShowSketches && IsAnalysis);
			bool resume = false;
			Tagging.EventAdded += (t, ms) => {
				Zone.Refresh ();
				// Campo grande para marcar dónde ha ocurrido; el vídeo espera mientras se elige.
				// Las tarjetas no van al campo, pero siempre piden el jugador (la expulsión lo saca de pista).
				if ((Prefs.AskZone && ZoneViewModel.UsesZone (p, t)) || Lineups.IsCard (t)) {
					if (Player?.IsPlaying == true) {
						Player.PlayPauseCommand.Execute (null);
						resume = true;
					}
					Zone.Ask ();
				}
			};
			Zone.PropertyChanged += (s, e) => {
				if (e.PropertyName == nameof (ZoneViewModel.Asking) && !Zone.Asking && resume) {
					resume = false;
					if (Player?.IsPlaying == false)
						Player.PlayPauseCommand.Execute (null);
				}
			};
			Timeline.PropertyChanged += (s, e) => {
				if (e.PropertyName == nameof (TimelineViewModel.Selected))
					Zone.Refresh ();
			};
			Periods = new PeriodsViewModel (p, () => new Time ((int)(Player?.Position ?? 0)), () => {
				Projects.Save (p);
				Clock?.Update ();
				UpdateSetup ();
			});
			Clock = new MatchClockViewModel (p, () => (int)(Player?.Position ?? 0), () => Projects.Save (p));
			Tagging.EventAdded += (t, ms) => Clock.Update ();
			Timeline.PropertyChanged += (s, e) => {
				if (e.PropertyName == nameof (TimelineViewModel.Version))
					Clock.Update ();
			};
			if (Player != null)
				Player.PropertyChanged += (s, e) => {
					if (e.PropertyName == nameof (PlayerViewModel.Position)) {
						Clock.Update ();
						Players?.PositionChanged ();
					}
				};
			Setup = new ScoreboardSetupViewModel (p, FrameSourceFactory, () => {
				Projects.Save (p);
				UpdateSetup ();
			});
			Drawing = new DrawingViewModel (p, () => (int)(Player?.Position ?? 0), ms => FrameAt (p, ms), () => Projects.Save (p));
			Setup.StopsChanged += () => Clock?.Update ();
			Tagging.EventAdded += (t, ms) => Players.Refresh ();
			Timeline.PropertyChanged += (s, e) => {
				if (e.PropertyName == nameof (TimelineViewModel.Selected))
					Players.Refresh ();
			};
			var d = p.Description;
			ProjectName = string.IsNullOrWhiteSpace (d.Competition) ? d.LocalName + " – " + d.VisitorName :
				d.LocalName + " – " + d.VisitorName + " · " + d.Competition;
			ProjectSummary = Summary (d);
			SetupDismissed = false;
			UpdateSetup ();
			Section = Section.Analysis;
			if (p.Description.FileSet.Count > 0)
				Player?.Open (p.Description.FileSet [0]);
			if (FrameSourceFactory != null && Setup.NeedsSetup)
				_ = Setup.Start ();
			else if (FrameSourceFactory != null && p.Scoreboard?.NoClock == false && p.Scoreboard.StartMs == null)
				_ = Setup.ScanStops ();
		}

		[ObservableProperty]
		[NotifyPropertyChangedFor (nameof (IsAnalysis), nameof (ShowTabs))]
		Section section = Section.Projects;

		[ObservableProperty] bool leftPaneVisible = true;
		[ObservableProperty] bool rightPaneVisible = true;
		[ObservableProperty] bool timelineVisible = true;

		[ObservableProperty]
		[NotifyPropertyChangedFor (nameof (HasProject), nameof (WindowTitle), nameof (ProjectTitle))]
		string projectName;

		[ObservableProperty] string status = "Listo";

		public bool IsAnalysis => Section == Section.Analysis;

		public bool HasProject => !string.IsNullOrEmpty (ProjectName);

		public string ProjectTitle => HasProject ? ProjectName : "Ningún proyecto abierto";

		public string WindowTitle => HasProject ? ProjectName + " — Futsal5 Lab" : "Futsal5 Lab";

		[RelayCommand]
		void ShowSection (Section s)
		{
			// Sin equipo elegido solo se puede estar en «Mis equipos»
			if (RequireTeam && s != Section.MyTeams && Projects?.ActiveTeam == null)
				return;
			if (s == Section.MyTeams)
				MyTeams?.Reload ();
			Section = s;
		}

		[RelayCommand]
		void ToggleLeftPane () => LeftPaneVisible = !LeftPaneVisible;

		[RelayCommand]
		void ToggleRightPane () => RightPaneVisible = !RightPaneVisible;

		/// <summary>Lo pone la ventana: hay un campo de texto con el foco (Intro o Espacio son para él).</summary>
		public Func<bool> TextFocused { get; set; }

		/// <summary>Las teclas del reproductor solo actúan en Análisis y sin ventanas encima ni texto en edición.
		/// Probado en Windows (20/12/2026): el vídeo arrancaba solo con Intro en un campo de texto o con
		/// Espacio en otra pestaña, donde no se ve el vídeo.</summary>
		bool PlayerKeysOn => IsAnalysis && Zone?.Asking != true && !Search.IsOpen && !ShortcutsOpen && TextFocused?.Invoke () != true;

		/// <summary>Flechas: un fotograma o un salto, solo en Análisis (en otra pestaña el vídeo no se ve).</summary>
		public System.Windows.Input.ICommand PlayerKey (System.Windows.Input.ICommand c) =>
			new RelayCommand (() => {
				if (PlayerKeysOn && c?.CanExecute (null) == true)
					c.Execute (null);
			});

		/// <summary>Espacio: reproducir o pausar.</summary>
		[RelayCommand]
		void PlayPauseKey ()
		{
			if (PlayerKeysOn && Player?.PlayPauseCommand.CanExecute (null) == true)
				Player.PlayPauseCommand.Execute (null);
		}

		/// <summary>Intro: reproducir el evento seleccionado.</summary>
		[RelayCommand]
		void PlaySelectedKey ()
		{
			if (PlayerKeysOn)
				PlaySelected ();
		}

		/// <summary>Supr / Retroceso: borrar el evento seleccionado, solo donde se ve.</summary>
		[RelayCommand]
		void DeleteSelectedKey ()
		{
			if (PlayerKeysOn)
				DeleteSelected ();
		}

		/// <summary>Intro: reproduce solo el evento seleccionado.</summary>
		[RelayCommand]
		void PlaySelected ()
		{
			var e = Timeline?.Selected;
			if (e != null)
				Player?.PlaySegment (e.Start.MSeconds, e.Stop.MSeconds);
		}

		/// <summary>Supr: borra el evento seleccionado.</summary>
		[RelayCommand]
		void DeleteSelected ()
		{
			var sel = Timeline?.Selected;
			string name = sel?.EventType?.Name;
			if (Timeline?.DeleteSelected () == true) {
				var p = Project;
				Push ("Borrar " + name, () => p.Timeline.Add (sel), () => p.RemoveEvents (new List<TimelineEvent> { sel }));
				Tagging?.Recount ();
				Status = "Evento eliminado: " + name;
			}
		}

		// Deshacer / rehacer: crear, mover/redimensionar y borrar eventos.
		readonly Stack<(string Label, Action Undo, Action Redo)> undo = new (), redo = new ();

		void Push (string label, Action u, Action r)
		{
			undo.Push ((label, u, r));
			redo.Clear ();
			UndoCommand.NotifyCanExecuteChanged ();
			RedoCommand.NotifyCanExecuteChanged ();
		}

		/// <summary>Un evento se ha movido o redimensionado en la línea temporal.</summary>
		public void EventEdited (TimelineEvent e, int s0, int t0)
		{
			int s1 = e.Start.MSeconds, t1 = e.Stop.MSeconds;
			Timeline?.EventEdited (e);
			Push ("Editar " + e.EventType.Name, () => { e.Start = new Time (s0); e.Stop = new Time (t0); },
				() => { e.Start = new Time (s1); e.Stop = new Time (t1); });
		}

		bool CanUndo => undo.Count > 0;
		bool CanRedo => redo.Count > 0;

		[RelayCommand (CanExecute = nameof (CanUndo))]
		void Undo () => Step (undo, redo, true);

		[RelayCommand (CanExecute = nameof (CanRedo))]
		void Redo () => Step (redo, undo, false);

		void Step (Stack<(string, Action, Action)> from, Stack<(string, Action, Action)> to, bool isUndo)
		{
			var st = from.Pop ();
			(isUndo ? st.Item2 : st.Item3) ();
			to.Push (st);
			if (Timeline != null)
				Timeline.Selected = null;
			Projects.Save (Project);
			Timeline?.Refresh ();
			Tagging?.Recount ();
			Statistics?.Refresh ();
			Players?.Refresh ();
			Toast = null;
			Status = (isUndo ? "Deshecho: " : "Rehecho: ") + st.Item1;
			UndoCommand.NotifyCanExecuteChanged ();
			RedoCommand.NotifyCanExecuteChanged ();
		}

		[RelayCommand]
		void ToggleTimeline () => TimelineVisible = !TimelineVisible;
	}
}
