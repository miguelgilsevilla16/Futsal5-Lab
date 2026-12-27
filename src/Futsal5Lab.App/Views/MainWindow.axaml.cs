//
//  Copyright (C) 2026 Futsal5Lab contributors
//
//  This program is free software; you can redistribute it and/or modify
//  it under the terms of the GNU General Public License as published by
//  the Free Software Foundation; either version 3 of the License, or
//  (at your option) any later version.
//
using System.ComponentModel;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Futsal5Lab.Core.Store.Playlists;
using System.Threading.Tasks;
using Avalonia.Markup.Xaml;
using Futsal5Lab.App.ViewModels;

namespace Futsal5Lab.App.Views
{
	public partial class MainWindow : Window
	{
		// Último tamaño de cada panel, para restaurarlo al volver a mostrarlo.
		GridLength leftWidth = new GridLength (248), rightWidth = new GridLength (300), timelineHeight = new GridLength (214);

		public MainWindow ()
		{
			InitializeComponent ();
			Closing += (s, e) => {
				if (DataContext is MainWindowViewModel m && m.HoldCloseForPendingTemplates ())
					e.Cancel = true;
			};
			AddHandler (KeyDownEvent, OnEditorKey, Avalonia.Interactivity.RoutingStrategies.Tunnel);
			AddHandler (KeyDownEvent, OnTagKey, Avalonia.Interactivity.RoutingStrategies.Tunnel);
			// Esc llega ya gestionada por Avalonia: este manejador la recibe igualmente para cerrar los atajos
			AddHandler (KeyDownEvent, (s, e) => {
				if (e.Key == Avalonia.Input.Key.Escape && DataContext is MainWindowViewModel m && m.ShortcutsOpen) {
					m.ShortcutsOpen = false;
					e.Handled = true;
				}
			}, Avalonia.Interactivity.RoutingStrategies.Tunnel, handledEventsToo: true);
			var hs = this.FindControl<ScrollViewer> ("TimelineHScroll");
			var rs = this.FindControl<ScrollViewer> ("TimelineRulerScroll");
			hs.AddHandler (PointerWheelChangedEvent, OnTimelineWheel, Avalonia.Interactivity.RoutingStrategies.Tunnel);
			rs.AddHandler (PointerWheelChangedEvent, OnTimelineWheel, Avalonia.Interactivity.RoutingStrategies.Tunnel);
			var view = this.FindControl<TimelineControl> ("TimelineView");
			var ruler = this.FindControl<TimelineControl> ("TimelineRuler");
			hs.ScrollChanged += (s, e) => {
				rs.Offset = new Vector (hs.Offset.X, 0);
				view.InvalidateVisual ();
				ruler.InvalidateVisual ();
			};
			rs.ScrollChanged += (s, e) => ruler.InvalidateVisual ();
			// Las categorías de «Exportar clips» se releen cada vez que se abre el desplegable
			this.FindControl<Button> ("ExportClipsButton").Flyout.Opened += (s, e) => (DataContext as MainWindowViewModel)?.ClipExport?.Refresh ();
			// La sección sigue a la pestaña marcada, no solo al clic: teclado, lectores de pantalla y automatización marcan sin clic.
			foreach (var (name, section) in NavTabs)
				this.FindControl<RadioButton> (name).IsCheckedChanged += (s, e) => {
					if (((RadioButton)s).IsChecked == true && DataContext is MainWindowViewModel vm && vm.Section != section)
						vm.Section = section;
				};
		}

		static readonly (string Name, Section Section) [] NavTabs = {
			("TabProjects", Section.Projects), ("TabAnalysis", Section.Analysis), ("TabDashboards", Section.Dashboards),
			("TabTeams", Section.Teams), ("TabStatistics", Section.Statistics), ("TabSeason", Section.Season),
		};

		void OnRosterFlyoutOpened (object sender, System.EventArgs e) => (DataContext as MainWindowViewModel)?.Players?.OpenRosters ();

		async void OnBackupDirClick (object sender, RoutedEventArgs e)
		{
			if (DataContext is not MainWindowViewModel vm || TopLevel.GetTopLevel (this) is not TopLevel top)
				return;
			var dirs = await top.StorageProvider.OpenFolderPickerAsync (new Avalonia.Platform.Storage.FolderPickerOpenOptions { Title = "Carpeta de las copias de seguridad" });
			if (dirs.Count > 0 && Avalonia.Platform.Storage.StorageProviderExtensions.TryGetLocalPath (dirs [0]) is string dir)
				vm.Backups.SetDir (dir);
		}

		async void OnExportClipsClick (object sender, RoutedEventArgs e)
		{
			if (DataContext is not MainWindowViewModel vm || vm.ClipExport == null || TopLevel.GetTopLevel (this) is not TopLevel top)
				return;
			var file = await PickMp4 (top, "Exportar clips", "clips.mp4");
			if (file != null)
				vm.ClipExport.Export (file);
		}

		/// <summary>Exporta una lista guardada: el botón está dentro de la fila de la lista, así que su DataContext es la lista.</summary>
		async void OnExportPlaylistClick (object sender, RoutedEventArgs e)
		{
			if (sender is not Button { DataContext: Playlist list } || DataContext is not MainWindowViewModel vm || vm.ClipExport == null || TopLevel.GetTopLevel (this) is not TopLevel top)
				return;
			var file = await PickMp4 (top, "Exportar lista", list.Name + ".mp4");
			if (file != null)
				vm.ClipExport.ExportPlaylist (list, file);
		}

		void OnDeletePlaylistClick (object sender, RoutedEventArgs e)
		{
			if (sender is Button { DataContext: Playlist list } && DataContext is MainWindowViewModel vm)
				vm.ClipExport?.DeletePlaylist (list);
		}

		static async Task<string> PickMp4 (TopLevel top, string title, string suggested)
		{
			var file = await top.StorageProvider.SaveFilePickerAsync (new FilePickerSaveOptions {
				Title = title, SuggestedFileName = suggested, DefaultExtension = "mp4",
				FileTypeChoices = new[] { new FilePickerFileType ("Vídeo MP4") { Patterns = new[] { "*.mp4" } } }
			});
			return file?.TryGetLocalPath ();
		}

		void OnSearchKey (object sender, Avalonia.Input.KeyEventArgs e)
		{
			var s = (DataContext as MainWindowViewModel)?.Search;
			if (s == null)
				return;
			switch (e.Key) {
			case Avalonia.Input.Key.Escape: s.IsOpen = false; break;
			case Avalonia.Input.Key.Down: s.Index = System.Math.Min (s.Results.Count - 1, s.Index + 1); break;
			case Avalonia.Input.Key.Up: s.Index = System.Math.Max (0, s.Index - 1); break;
			case Avalonia.Input.Key.Enter: s.Pick (); break;
			default: return;
			}
			e.Handled = true;
		}

		void OnSearchPick (object sender, Avalonia.Input.TappedEventArgs e) => (DataContext as MainWindowViewModel)?.Search.Pick ();

		void OnShortcutsBackdrop (object sender, Avalonia.Input.PointerPressedEventArgs e)
		{
			if (e.Source == sender && DataContext is MainWindowViewModel vm)
				vm.ShortcutsOpen = false;
		}

		void OnSearchBackdrop (object sender, Avalonia.Input.PointerPressedEventArgs e)
		{
			if (e.Source == sender && DataContext is MainWindowViewModel vm)
				vm.Search.IsOpen = false;
		}

		/// <summary>Durante la reproducción, la línea temporal sigue al cabezal.</summary>
		void FollowPlayhead (MainWindowViewModel vm)
		{
			if (vm.Player == null || !vm.Player.Playing || vm.Timeline == null || !vm.Prefs.FollowPlayhead)
				return;
			var h = this.FindControl<ScrollViewer> ("TimelineHScroll");
			double x = vm.Player.Position / 1000 * vm.Timeline.Zoom;
			if (x < h.Offset.X || x > h.Offset.X + h.Viewport.Width - 16)
				h.Offset = new Vector (System.Math.Max (0, x - h.Viewport.Width * 0.1), h.Offset.Y);
		}

		/// <summary>Rueda: pistas en vertical; Mayús: horizontal; Ctrl: zoom.</summary>
		void OnTimelineWheel (object sender, Avalonia.Input.PointerWheelEventArgs e)
		{
			var vm = DataContext as MainWindowViewModel;
			var v = this.FindControl<ScrollViewer> ("TimelineScroll");
			var h = this.FindControl<ScrollViewer> ("TimelineHScroll");
			if (e.KeyModifiers.HasFlag (Avalonia.Input.KeyModifiers.Control) && vm?.Timeline != null)
				vm.Timeline.Zoom = System.Math.Clamp (vm.Timeline.Zoom * (e.Delta.Y > 0 ? 1.25 : 0.8), 0.5, 60);
			else if (e.KeyModifiers.HasFlag (Avalonia.Input.KeyModifiers.Shift))
				h.Offset = new Vector (h.Offset.X - e.Delta.Y * 60, h.Offset.Y);
			else
				v.Offset = new Vector (v.Offset.X, v.Offset.Y - e.Delta.Y * 48);
			e.Handled = true;
		}

		/// <summary>Muestra en la línea temporal la pista y el momento del último evento creado.</summary>
		void RevealLastEvent (TimelineViewModel tl)
		{
			if (tl.LastAdded.Track < 0)
				return;
			var v = this.FindControl<ScrollViewer> ("TimelineScroll");
			var h = this.FindControl<ScrollViewer> ("TimelineHScroll");
			double y = tl.LastAdded.Track * TimelineControl.ROW;
			if (y < v.Offset.Y || y + TimelineControl.ROW > v.Offset.Y + v.Viewport.Height)
				v.Offset = new Vector (v.Offset.X, System.Math.Max (0, y - v.Viewport.Height / 2));
			double x = tl.LastAdded.Ms / 1000 * tl.Zoom;
			if (x < h.Offset.X || x > h.Offset.X + h.Viewport.Width)
				h.Offset = new Vector (System.Math.Max (0, x - h.Viewport.Width / 2), h.Offset.Y);
		}

		/// <summary>Atajos del panel de etiquetado (letras y números; con Mayús o Ctrl como en el Programa A).</summary>
		/// <summary>Teclas de reproductor y de deshacer. Antes eran atajos de la ventana y se las quitaban a los campos
		/// de texto: Retroceso, Supr, flechas y Ctrl+Z no funcionaban al escribir un nombre (probado en Windows, 22/12/2026).
		/// Con un campo de texto con el foco no se tocan; en el resto, igual que antes (también con un botón con el foco).</summary>
		void OnEditorKey (object sender, Avalonia.Input.KeyEventArgs e)
		{
			if (e.Handled || DataContext is not MainWindowViewModel vm)
				return;
			if (TopLevel.GetTopLevel (this)?.FocusManager?.GetFocusedElement () is TextBox)
				return;
			var none = Avalonia.Input.KeyModifiers.None;
			var shift = Avalonia.Input.KeyModifiers.Shift;
			var ctrl = Avalonia.Input.KeyModifiers.Control;
			System.Windows.Input.ICommand c = (e.Key, e.KeyModifiers) switch {
				(Avalonia.Input.Key.Space, var m) when m == none => vm.PlayPauseKeyCommand,
				(Avalonia.Input.Key.Enter, var m) when m == none => vm.PlaySelectedKeyCommand,
				(Avalonia.Input.Key.Delete, var m) when m == none => vm.DeleteSelectedKeyCommand,
				(Avalonia.Input.Key.Back, var m) when m == none => vm.DeleteSelectedKeyCommand,
				(Avalonia.Input.Key.Right, var m) when m == none => vm.PlayerKey (vm.Player?.NextFrameCommand),
				(Avalonia.Input.Key.Left, var m) when m == none => vm.PlayerKey (vm.Player?.PreviousFrameCommand),
				(Avalonia.Input.Key.Right, var m) when m == shift => vm.PlayerKey (vm.Player?.SkipForwardCommand),
				(Avalonia.Input.Key.Left, var m) when m == shift => vm.PlayerKey (vm.Player?.SkipBackCommand),
				(Avalonia.Input.Key.Z, var m) when m == ctrl => vm.UndoCommand,
				(Avalonia.Input.Key.Y, var m) when m == ctrl => vm.RedoCommand,
				(Avalonia.Input.Key.Z, var m) when m == (ctrl | shift) => vm.RedoCommand,
				_ => null
			};
			if (c == null)
				return;
			if (c.CanExecute (null))
				c.Execute (null);
			e.Handled = true;
		}

		void OnTagKey (object sender, Avalonia.Input.KeyEventArgs e)
		{
			var vm = DataContext as MainWindowViewModel;
			// Con la ventana de atajos abierta las teclas no etiquetan (Esc la cierra en otro manejador)
			if (vm?.ShortcutsOpen == true) {
				e.Handled = true;
				return;
			}
			if (vm?.Tagging == null || !vm.IsAnalysis || e.Source is TextBox || vm.Search.IsOpen)
				return;
			uint key;
			if (e.Key >= Avalonia.Input.Key.A && e.Key <= Avalonia.Input.Key.Z)
				key = (uint)('a' + (e.Key - Avalonia.Input.Key.A));
			else if (e.Key >= Avalonia.Input.Key.D0 && e.Key <= Avalonia.Input.Key.D9)
				key = (uint)('0' + (e.Key - Avalonia.Input.Key.D0));
			else
				return; // shortcut: solo letras y números; ampliar con la tabla de Keyboard si hace falta
			int mod = e.KeyModifiers.HasFlag (Avalonia.Input.KeyModifiers.Shift) ? (int)Futsal5Lab.Core.Common.Keyboard.KeyvalFromName ("Shift_L") :
				e.KeyModifiers.HasFlag (Avalonia.Input.KeyModifiers.Control) ? (int)Futsal5Lab.Core.Common.Keyboard.KeyvalFromName ("Control_L") :
				e.KeyModifiers.HasFlag (Avalonia.Input.KeyModifiers.Alt) ? (int)Futsal5Lab.Core.Common.Keyboard.KeyvalFromName ("Alt_L") : -1;
			if (vm.Tagging.TryTagByKey (new Futsal5Lab.Core.Store.HotKey { Key = (int)key, Modifier = mod }))
				e.Handled = true;
			// M silencia solo si ningún botón del panel usa la M (la plantilla de fútbol sala la usa para la roja).
			// Antes era un atajo de la ventana y se adelantaba al etiquetado: la M nunca marcaba la roja.
			else if (e.Key == Avalonia.Input.Key.M && e.KeyModifiers == Avalonia.Input.KeyModifiers.None &&
			         vm.Player?.ToggleMuteCommand.CanExecute (null) == true) {
				vm.Player.ToggleMuteCommand.Execute (null);
				e.Handled = true;
			}
		}

		protected override void OnDataContextChanged (System.EventArgs e)
		{
			base.OnDataContextChanged (e);
			if (DataContext is MainWindowViewModel vm) {
				vm.TextFocused = () => TopLevel.GetTopLevel (this)?.FocusManager?.GetFocusedElement () is TextBox;
				vm.PropertyChanged += OnViewModelChanged;
				vm.Search.PropertyChanged += (s, e) => {
					if (e.PropertyName == nameof (SearchViewModel.IsOpen)) {
						UpdateVideo (vm);
						if (vm.Search.IsOpen)
							Avalonia.Threading.Dispatcher.UIThread.Post (() => this.FindControl<TextBox> ("SearchBox").Focus ());
					}
				};
				vm.PropertyChanged += (s, e) => {
					if (e.PropertyName == nameof (MainWindowViewModel.ShortcutsOpen))
						UpdateVideo (vm);
				};
				this.FindControl<TimelineControl> ("TimelineView").EventEdited += (ev, s0, t0) => vm.EventEdited (ev, s0, t0);
				this.FindControl<TimelineControl> ("TimelineView").EventActivated += ev => {
					vm.Timeline.Selected = ev;
					vm.PlaySelectedCommand.Execute (null);
				};
				if (vm.Player != null)
					vm.Player.PropertyChanged += (s, e) => {
						if (e.PropertyName == nameof (PlayerViewModel.Position))
							FollowPlayhead (vm);
					};
				vm.PropertyChanged += (s, e) => {
					if (e.PropertyName == nameof (MainWindowViewModel.Timeline) && vm.Timeline != null)
						vm.Timeline.RevealRequested += () =>
							Avalonia.Threading.Dispatcher.UIThread.Post (() => RevealLastEvent (vm.Timeline), Avalonia.Threading.DispatcherPriority.Background);
				};
				// El vídeo es una ventana nativa y tapa cualquier ventana emergente de Avalonia:
				// mientras haya una se oculta y se reduce a 1 px.
				vm.PropertyChanged += (s, e) => {
					if (e.PropertyName == nameof (MainWindowViewModel.Zone) && vm.Zone != null)
						vm.Zone.PropertyChanged += (s2, e2) => {
							if (e2.PropertyName == nameof (ZoneViewModel.Asking))
								UpdateVideo (vm);
						};
				};
				vm.PropertyChanged += (s, e) => {
					if (e.PropertyName == nameof (MainWindowViewModel.Setup) && vm.Setup != null)
						vm.Setup.PropertyChanged += (s2, e2) => {
							if (e2.PropertyName == nameof (ScoreboardSetupViewModel.BlocksVideo))
								UpdateVideo (vm);
						};
				};
				if (vm.Player != null)
					vm.Player.PropertyChanged += (s, e) => {
						if (e.PropertyName == nameof (PlayerViewModel.Loaded))
							UpdateVideo (vm);
					};
				vm.PropertyChanged += (s, e) => {
					if (e.PropertyName == nameof (MainWindowViewModel.Drawing) && vm.Drawing != null)
						vm.Drawing.PropertyChanged += (s3, e3) => {
							if (e3.PropertyName == nameof (DrawingViewModel.IsOpen))
								UpdateVideo (vm);
						};
				};
				vm.PropertyChanged += (s, e) => {
					if (e.PropertyName == nameof (MainWindowViewModel.SketchPlayback) && vm.SketchPlayback != null)
						vm.SketchPlayback.PropertyChanged += (s4, e4) => UpdateVideo (vm);
				};
				if (vm.Player != null)
					this.FindControl<VideoHost> ("Video").HandleCreated += h => vm.Player.WindowHandle = h;
				Apply (vm);
			}
		}

		void UpdateVideo (MainWindowViewModel vm)
		{
			var v = this.FindControl<VideoHost> ("Video");
			bool blocked = vm.Setup?.BlocksVideo == true || vm.Zone?.Asking == true || vm.Drawing?.IsOpen == true
				|| vm.ShortcutsOpen || vm.Search?.IsOpen == true || vm.SketchPlayback?.Image != null;
			v.IsVisible = vm.Player?.Loaded == true && !blocked;
			v.Width = blocked ? 1 : double.NaN;
			v.Height = blocked ? 1 : double.NaN;
		}

		void OnViewModelChanged (object sender, PropertyChangedEventArgs e)
		{
			Apply ((MainWindowViewModel)sender);
		}

		void Apply (MainWindowViewModel vm)
		{
			Grid ws = this.FindControl<Grid> ("Workspace");
			ColumnDefinition left = ws.ColumnDefinitions [0], right = ws.ColumnDefinitions [4];
			RowDefinition bottom = ws.RowDefinitions [2];

			if (vm.LeftPaneVisible && left.Width.Value == 0)
				left.Width = leftWidth;
			else if (!vm.LeftPaneVisible && left.Width.Value > 0) {
				leftWidth = left.Width;
				left.Width = new GridLength (0);
			}
			if (vm.RightPaneVisible && right.Width.Value == 0)
				right.Width = rightWidth;
			else if (!vm.RightPaneVisible && right.Width.Value > 0) {
				rightWidth = right.Width;
				right.Width = new GridLength (0);
			}
			if (vm.TimelineVisible && bottom.Height.Value == 0)
				bottom.Height = timelineHeight;
			else if (!vm.TimelineVisible && bottom.Height.Value > 0) {
				timelineHeight = bottom.Height;
				bottom.Height = new GridLength (0);
			}
			this.FindControl<Control> ("LeftPane").IsVisible = vm.LeftPaneVisible;
			this.FindControl<Control> ("LeftSplitter").IsVisible = vm.LeftPaneVisible;
			this.FindControl<Control> ("RightPane").IsVisible = vm.RightPaneVisible;
			this.FindControl<Control> ("RightSplitter").IsVisible = vm.RightPaneVisible;
			this.FindControl<Control> ("Timeline").IsVisible = vm.TimelineVisible;
			this.FindControl<Control> ("BottomSplitter").IsVisible = vm.TimelineVisible;

			var tab = System.Array.Find (NavTabs, t => t.Section == vm.Section);
			if (tab.Name != null)
				this.FindControl<RadioButton> (tab.Name).IsChecked = true;
			this.FindControl<Control> ("MyTeamsPage").IsVisible = vm.Section == Section.MyTeams && vm.MyTeams != null;
			bool projectsPage = vm.Section == Section.Projects && vm.Projects != null;
			this.FindControl<Control> ("ProjectsPage").IsVisible = projectsPage;
			this.FindControl<Control> ("DashboardsPage").IsVisible = vm.Section == Section.Dashboards && vm.Dashboards != null;
			this.FindControl<Control> ("TeamsPage").IsVisible = vm.Section == Section.Teams && vm.Teams != null;
			this.FindControl<Control> ("StatisticsPage").IsVisible = vm.Section == Section.Statistics && vm.Statistics != null;
			this.FindControl<Control> ("SeasonPage").IsVisible = vm.Section == Section.Season && vm.Season != null;
			this.FindControl<TextBlock> ("SectionMessage").Text = vm.Section switch {
				Section.Projects => projectsPage ? "" : "Gestor de proyectos no disponible.",
				Section.Dashboards => vm.Dashboards != null ? "" : "Editor de paneles no disponible.",
				Section.Teams => vm.Teams != null ? "" : "Editor de equipos no disponible.",
				Section.Statistics => vm.Statistics != null ? "" : "Abra un proyecto para ver sus estadísticas.",
				Section.Season => vm.Season != null ? "" : "Temporadas no disponibles.",
				_ => "",
			};
		}
	}
}
