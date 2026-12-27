using System.ComponentModel;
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
using Futsal5Lab.App.Templates;
using Avalonia.Media;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Futsal5Lab.Core.Common;
using Futsal5Lab.Core.Interfaces;
using Futsal5Lab.Core.Store;
using Futsal5Lab.Core.Store.Templates;
using LColor = Futsal5Lab.Core.Common.Color;

namespace Futsal5Lab.App.ViewModels
{
	/// <summary>
	/// Lista de plantillas (crear, duplicar, eliminar, guardar). Las del sistema son de solo
	/// lectura: se duplican para modificarlas, como en el Programa A.
	/// </summary>
	public abstract partial class TemplateEditorViewModel : ObservableObject
	{
		protected abstract ITemplateProvider Provider { get; }
		protected abstract void LoadTemplate (string name);
		/// <summary>Pasa las filas a la plantilla; devuelve un error o null.</summary>
		protected abstract string ApplyRows ();
		protected abstract void SaveCurrent ();
		protected abstract void CreateNew (string name);

		public ObservableCollection<string> Names { get; } = new ObservableCollection<string> ();

		[ObservableProperty]
		[NotifyCanExecuteChangedFor (nameof (SaveCommand), nameof (DeleteCommand), nameof (DuplicateCommand))]
		string selectedName;

		[ObservableProperty]
		[NotifyCanExecuteChangedFor (nameof (SaveCommand), nameof (DeleteCommand))]
		bool isStatic;

		[ObservableProperty] string message;
		[ObservableProperty] bool confirmDelete;

		[ObservableProperty]
		[NotifyCanExecuteChangedFor (nameof (NewCommand))]
		string newName;

		/// <summary>Se lanza tras guardar, crear o borrar (para refrescar otras listas).</summary>
		public event Action Changed;

		/// <summary>Vuelve a leer la lista (p. ej. al crear un equipo con su plantilla desde «Mis equipos»).</summary>
		public void ReloadNames ()
		{
			SavePending ();
			Reload (SelectedName);
		}

		protected void Reload (string select = null)
		{
			Names.Clear ();
			foreach (var n in Provider.TemplatesNames.OrderBy (n => n))
				Names.Add (n);
			SelectedName = select != null && Names.Contains (select) ? select : Names.FirstOrDefault ();
		}

		// --- Cambios sin guardar: se guardan solos al cambiar de plantilla o de sección ---
		/// <summary>Hay cambios en la plantilla abierta que aún no se han guardado.</summary>
		public bool HasChanges { get; protected set; }
		bool loading, skipLoad;
		string blocked;

		protected void MarkDirty ()
		{
			if (!loading)
				HasChanges = true;
		}

		/// <summary>Marca cambios al añadir, quitar o editar filas.</summary>
		protected void Watch<T> (ObservableCollection<T> rows) where T : INotifyPropertyChanged
		{
			rows.CollectionChanged += (s, e) => {
				if (e.NewItems != null)
					foreach (T r in e.NewItems)
						r.PropertyChanged += (_, __) => MarkDirty ();
				MarkDirty ();
			};
		}

		/// <summary>Guarda los cambios pendientes, si los hay. Devuelve el error si no se pueden guardar.</summary>
		public string SavePending ()
		{
			if (!HasChanges || SelectedName == null || IsStatic)
				return null;
			string err = ApplyRows () ?? Try (SaveCurrent);
			if (err != null) {
				Message = "Cambios sin guardar en «" + SelectedName + "»: " + err;
				return err;
			}
			HasChanges = false;
			Changed?.Invoke ();
			return null;
		}

		partial void OnSelectedNameChanging (string oldValue, string newValue)
		{
			// Antes se perdían los cambios en silencio al elegir otra plantilla
			if (!skipLoad && oldValue != null && SavePending () != null)
				blocked = oldValue;
		}

		partial void OnSelectedNameChanged (string value)
		{
			if (skipLoad) {
				skipLoad = false;
				return;
			}
			if (blocked != null) {
				// No se pudo guardar: se vuelve a la plantilla con cambios, sin recargarla
				var back = blocked;
				blocked = null;
				Avalonia.Threading.Dispatcher.UIThread.Post (() => { skipLoad = true; SelectedName = back; });
				return;
			}
			ConfirmDelete = false;
			Message = null;
			HasChanges = false;
			if (value == null)
				return;
			loading = true;
			try {
				LoadTemplate (value);
				IsStatic = Provider.IsSystem (value);
				if (!IsStatic)
					AddBlankRow ();
			} finally {
				loading = false;
			}
		}

		/// <summary>Fila vacía al final (como en una hoja de cálculo): al escribir su nombre pasa a ser real
		/// y aparece otra vacía debajo. Mientras está vacía no se guarda ni cuenta.</summary>
		protected virtual void AddBlankRow ()
		{
		}

		bool Editable => SelectedName != null && !IsStatic;
		bool HasSelection => SelectedName != null;
		bool CanCreate => !string.IsNullOrWhiteSpace (NewName);

		/// <summary>Nombre propuesto al duplicar: «X copia», «X copia 2»…</summary>
		public string SuggestedCopyName {
			get {
				if (SelectedName == null)
					return "";
				string name = SelectedName + " copia";
				for (int i = 2; Names.Contains (name); i++)
					name = SelectedName + " copia " + i;
				return name;
			}
		}

		string Try (Action a)
		{
			try {
				a ();
				return null;
			} catch (Exception ex) {
				return "No se pudo: " + ex.Message;
			}
		}

		[RelayCommand (CanExecute = nameof (CanCreate))]
		void New ()
		{
			if (SavePending () != null)
				return;
			string name = NewName.Trim ();
			if (Provider.Exists (name) || Names.Contains (name)) {
				Message = "Ya existe una plantilla con ese nombre.";
				return;
			}
			Message = Try (() => CreateNew (name));
			if (Message != null)
				return;
			NewName = "";
			Reload (name);
			Changed?.Invoke ();
		}

		[RelayCommand (CanExecute = nameof (HasSelection))]
		void Duplicate ()
		{
			// La copia lleva los cambios que se acaban de hacer
			if (SavePending () != null)
				return;
			// Si se ha escrito un nombre en «Nombre de la nueva plantilla», la copia se llama así (antes se ignoraba)
			string wanted = NewName?.Trim ();
			if (!string.IsNullOrEmpty (wanted) && Names.Contains (wanted)) {
				Message = "Ya existe una plantilla llamada «" + wanted + "».";
				return;
			}
			string name = !string.IsNullOrEmpty (wanted) ? wanted : SelectedName + " copia";
			for (int i = 2; Names.Contains (name); i++)
				name = SelectedName + " copia " + i;
			Message = Try (() => Provider.Copy (SelectedName, name));
			if (Message != null)
				return;
			NewName = "";
			Reload (name);
			Message = "Duplicada como «" + name + "».";
			Changed?.Invoke ();
		}

		[RelayCommand (CanExecute = nameof (Editable))]
		void Delete ()
		{
			if (!ConfirmDelete) {
				ConfirmDelete = true;
				return;
			}
			Provider.Delete (SelectedName);
			HasChanges = false;
			Reload ();
			Changed?.Invoke ();
		}

		[RelayCommand (CanExecute = nameof (Editable))]
		void Save ()
		{
			Message = ApplyRows ();
			if (Message != null)
				return;
			Message = Try (SaveCurrent) ?? "Guardado.";
			if (Message == "Guardado.")
				HasChanges = false;
			Changed?.Invoke ();
		}
	}

	/// <summary>Fila del editor de paneles: una categoría (botón de etiquetado).</summary>
	public partial class CategoryRow : ObservableObject
	{
		public AnalysisEventButton Button { get; set; }
		/// <summary>Fila vacía del final: aún no es una categoría.</summary>
		[ObservableProperty] bool isNew;
		[ObservableProperty] string name;
		[ObservableProperty] string color = "#4784CF";
		[ObservableProperty] string key;
		[ObservableProperty] decimal before = 5;
		[ObservableProperty] decimal after = 5;
		/// <summary>¿Se marca en el campo dónde ocurre? null = categoría nueva, aún sin responder.</summary>
		[ObservableProperty, NotifyPropertyChangedFor (nameof (FieldAsked), nameof (FieldPending), nameof (FieldPendingShown))] bool? usesField = false;
		public bool FieldAsked => UsesField != null;
		public bool FieldPending => UsesField == null;
		/// <summary>La pregunta «¿Campo?» no se muestra en la fila vacía del final.</summary>
		public bool FieldPendingShown => FieldPending && !IsNew;
		partial void OnIsNewChanged (bool value) => OnPropertyChanged (nameof (FieldPendingShown));

		[RelayCommand]
		void SetField (string yes) => UsesField = yes == "1";

		public IBrush Swatch => LColor.Parse (Color) is LColor c ? new SolidColorBrush (Avalonia.Media.Color.FromRgb (c.R, c.G, c.B)) : Brushes.Transparent;
		partial void OnColorChanged (string value) => OnPropertyChanged (nameof (Swatch));
	}

	public partial class DashboardEditorViewModel : TemplateEditorViewModel
	{
		readonly AppServices services;
		Dashboard current;

		public DashboardEditorViewModel (AppServices services)
		{
			this.services = services;
			Watch (Rows);
			Reload ();
		}

		protected override ITemplateProvider Provider => services.Dashboards;
		public ObservableCollection<CategoryRow> Rows { get; } = new ObservableCollection<CategoryRow> ();

		/// <summary>"s", "1", "⇧1", "Mayús+1" ↔ HotKey.</summary>
		public static HotKey ParseKey (string text)
		{
			text = (text ?? "").Trim ();
			int mod = -1;
			foreach (var p in new[] { "⇧", "Mayús+", "Shift+" })
				if (text.StartsWith (p, StringComparison.OrdinalIgnoreCase)) {
					mod = (int)Keyboard.KeyvalFromName ("Shift_L");
					text = text.Substring (p.Length);
				}
			if (text.Length == 0)
				return new HotKey ();
			if (text.Length != 1 || !char.IsLetterOrDigit (text [0]) || text [0] > 'z')
				return null;
			return new HotKey { Key = (int)Keyboard.KeyvalFromName (char.ToLowerInvariant (text [0]).ToString ()), Modifier = mod };
		}

		static string KeyText (HotKey k) => k != null && k.Defined ?
			k.ToString ().Replace ("<Shift_L>+", "⇧").Replace ("<Control_L>+", "Ctrl+").Replace ("<Alt_L>+", "Alt+").ToUpperInvariant () : "";

		protected override void LoadTemplate (string name)
		{
			current = services.Dashboards.Load (name);
			Rows.Clear ();
			// Paneles anteriores a la opción «Campo»: los eventos de campo de la plantilla de fútbol sala
			bool flagged = current.List.OfType<AnalysisEventButton> ().Any (b => b.EventType.TagFieldPosition);
			foreach (var b in current.List.OfType<AnalysisEventButton> ())
				Rows.Add (Row (b, flagged ? b.EventType.TagFieldPosition : FutsalTemplate.ZoneEvents.Contains (b.EventType.Name)));
			OnPropertyChanged (nameof (Predefined));
		}

		CategoryRow Row (AnalysisEventButton b, bool field) => new CategoryRow {
			Button = b, Name = b.EventType.Name, Color = "#" + b.EventType.Color.ToRGBString (false).TrimStart ('#'),
			Key = KeyText (b.HotKey), Before = b.Start?.TotalSeconds ?? 0, After = b.Stop?.TotalSeconds ?? 0, UsesField = field
		};

		/// <summary>Eventos predefinidos de fútbol sala que aún no están en el panel.</summary>
		public List<string> Predefined => FutsalTemplate.Catalog ().Select (b => b.EventType.Name)
			.Where (n => !Rows.Any (r => string.Equals (r.Name?.Trim (), n, StringComparison.OrdinalIgnoreCase))).ToList ();

		[ObservableProperty] string predefinedPick;

		/// <summary>Añade un evento predefinido con su color, duración, si va al campo y su tecla (si no está ya usada).</summary>
		partial void OnPredefinedPickChanged (string value)
		{
			if (string.IsNullOrEmpty (value))
				return;
			var b = FutsalTemplate.Catalog ().FirstOrDefault (x => x.EventType.Name == value);
			if (b != null) {
				var row = Row (b, b.EventType.TagFieldPosition);
				row.Button = null;
				if (Rows.Any (r => string.Equals ((r.Key ?? "").Trim (), row.Key, StringComparison.OrdinalIgnoreCase)))
					row.Key = "";
				int blank = Rows.Count > 0 && Rows [Rows.Count - 1].IsNew ? Rows.Count - 1 : Rows.Count;
				Rows.Insert (blank, row);
				Message = "Añadido «" + value + "»" + (row.Key == "" ? " sin tecla (la suya ya estaba usada)." : ".");
			}
			PredefinedPick = null;
			OnPropertyChanged (nameof (Predefined));
		}

		protected override void AddBlankRow ()
		{
			var blank = new CategoryRow { IsNew = true, Name = "", UsesField = null };
			blank.PropertyChanged += (s, e) => {
				if (e.PropertyName != nameof (CategoryRow.Name) || !blank.IsNew || string.IsNullOrWhiteSpace (blank.Name))
					return;
				// Categoría propia: hay que decir si se marca en el campo
				blank.IsNew = false;
				Message = "Nueva categoría: indique en «Campo» si quiere marcar dónde ocurre.";
				AddBlankRow ();
				OnPropertyChanged (nameof (Predefined));
			};
			Rows.Add (blank);
		}

		[RelayCommand]
		void RemoveRow (CategoryRow r)
		{
			if (r.IsNew)
				return;
			Rows.Remove (r);
			OnPropertyChanged (nameof (Predefined));
		}

		protected override string ApplyRows ()
		{
			var keys = new Dictionary<string, string> ();
			var rows = Rows.Where (r => !r.IsNew).ToList ();
			foreach (var r in rows) {
				if (string.IsNullOrWhiteSpace (r.Name))
					return "Hay una categoría sin nombre.";
				if (LColor.Parse (r.Color) == null)
					return "Color no válido en «" + r.Name + "» (use #RRGGBB).";
				var k = ParseKey (r.Key);
				if (k == null)
					return "Tecla no válida en «" + r.Name + "» (una letra o número, con ⇧ opcional).";
				if (k.Defined && keys.TryGetValue (k.ToString (), out var other))
					return "La tecla " + r.Key + " de «" + r.Name.Trim () + "» ya la usa «" + other + "».";
				if (k.Defined)
					keys [k.ToString ()] = r.Name.Trim ();
				if (r.UsesField == null)
					return "Indique si «" + r.Name + "» se marca en el campo (columna Campo: Sí o No).";
			}
			current.List.RemoveAll (b => b is AnalysisEventButton && !rows.Any (r => r.Button == b));
			int i = 0;
			foreach (var r in rows) {
				var b = r.Button;
				if (b == null) {
					b = r.Button = new AnalysisEventButton {
						EventType = new AnalysisEventType { SortMethod = SortMethodType.SortByStartTime },
						Position = new Point (10 + (i % 7) * 130, 10 + (i / 7) * 90), Width = 120, Height = 80
					};
					current.List.Add (b);
				}
				b.EventType.Name = r.Name.Trim ();
				b.EventType.Color = LColor.Parse (r.Color);
				b.HotKey = ParseKey (r.Key);
				b.Start = new Time { TotalSeconds = (int)r.Before };
				b.Stop = new Time { TotalSeconds = (int)r.After };
				b.EventType.TagFieldPosition = r.UsesField == true;
				i++;
			}
			return null;
		}

		protected override void SaveCurrent () => services.Dashboards.Update (current);

		protected override void CreateNew (string name) =>
			services.Dashboards.Save (new Dashboard { Name = name, GamePeriods = new List<string> { "1", "2" } });
	}

	/// <summary>Fila del editor de equipos: un jugador.</summary>
	public partial class PlayerRow : ObservableObject
	{
		public Player Player { get; set; }
		/// <summary>Fila vacía del final: aún no es un jugador.</summary>
		[ObservableProperty] bool isNew;
		[ObservableProperty] decimal? number;
		[ObservableProperty] string name;
		[ObservableProperty] string lastName;
		[ObservableProperty]
		[NotifyPropertyChangedFor (nameof (IsGoalkeeper))]
		string position;

		/// <summary>Casilla «Portero»: escribe o quita «Portero» en la posición (formato del Programa A).</summary>
		public bool IsGoalkeeper {
			get => Lineups.IsGoalkeeper (new Player { Position = Position });
			set {
				if (value == IsGoalkeeper)
					return;
				Position = value ? Lineups.GOALKEEPER : "";
			}
		}

		/// <summary>Foto del jugador (Futsal5Lab.Core.Common.Image) y su vista previa.</summary>
		public Futsal5Lab.Core.Common.Image PhotoImage { get; set; }
		[ObservableProperty] Avalonia.Media.Imaging.Bitmap photo;
	}

	/// <summary>Imágenes del modelo (PNG en el proyecto) para mostrarlas en la interfaz.</summary>
	public static class Images
	{
		/// <summary>Lado máximo de fotos y escudos guardados: suficiente para la interfaz y no infla los proyectos.</summary>
		public const int MAX_SIDE = 256;

		public static Avalonia.Media.Imaging.Bitmap ToBitmap (Futsal5Lab.Core.Common.Image img)
		{
			var png = img?.Serialize ();
			if (png == null)
				return null;
			using var ms = new System.IO.MemoryStream (png);
			return new Avalonia.Media.Imaging.Bitmap (ms);
		}

		/// <summary>Carga una imagen del disco reducida a MAX_SIDE; null y mensaje si no se puede leer.</summary>
		public static Futsal5Lab.Core.Common.Image Load (string path, out string error)
		{
			error = null;
			try {
				var img = Futsal5Lab.Core.Common.Image.LoadFromFile (path);
				if (img.Width > MAX_SIDE || img.Height > MAX_SIDE)
					img.ScaleInplace (MAX_SIDE, MAX_SIDE);
				return img;
			} catch (Exception ex) {
				error = "No se pudo abrir la imagen: " + ex.Message;
				return null;
			}
		}
	}

	public partial class TeamEditorViewModel : TemplateEditorViewModel
	{
		readonly AppServices services;
		Team current;

		public TeamEditorViewModel (AppServices services)
		{
			this.services = services;
			Watch (Rows);
			Reload ();
		}

		protected override ITemplateProvider Provider => services.Teams;
		public ObservableCollection<PlayerRow> Rows { get; } = new ObservableCollection<PlayerRow> ();

		[ObservableProperty] string teamName;
		[ObservableProperty] Avalonia.Media.Imaging.Bitmap shield;
		partial void OnTeamNameChanged (string value) => MarkDirty ();
		partial void OnShieldChanged (Avalonia.Media.Imaging.Bitmap value) => MarkDirty ();
		Futsal5Lab.Core.Common.Image shieldImage;

		protected override void LoadTemplate (string name)
		{
			current = services.Teams.Load (name);
			TeamName = current.TeamName;
			shieldImage = current.Shield;
			Shield = Images.ToBitmap (shieldImage);
			Rows.Clear ();
			foreach (var p in current.List)
				Rows.Add (new PlayerRow { Player = p, Number = p.Number, Name = p.Name, LastName = p.LastName, Position = p.Position,
					PhotoImage = p.Photo, Photo = Images.ToBitmap (p.Photo) });
		}

		/// <summary>Foto del jugador desde un fichero (se guarda al pulsar Guardar).</summary>
		public void SetPhoto (PlayerRow r, string path)
		{
			var img = Images.Load (path, out string error);
			Message = error;
			if (img == null)
				return;
			r.PhotoImage = img;
			r.Photo = Images.ToBitmap (img);
		}

		[RelayCommand]
		void ClearPhoto (PlayerRow r)
		{
			r.PhotoImage = null;
			r.Photo = null;
		}

		/// <summary>Escudo del equipo desde un fichero (se guarda al pulsar Guardar).</summary>
		public void SetShield (string path)
		{
			var img = Images.Load (path, out string error);
			Message = error;
			if (img == null)
				return;
			shieldImage = img;
			Shield = Images.ToBitmap (img);
		}

		[RelayCommand]
		void ClearShield ()
		{
			shieldImage = null;
			Shield = null;
		}

		protected override void AddBlankRow ()
		{
			// Sin dorsal propuesto: lo escribe el usuario
			var blank = new PlayerRow { IsNew = true, Name = "", Number = null };
			blank.PropertyChanged += (s, e) => {
				// También con solo el dorsal o el apellido: antes esa fila se perdía sin avisar
				if (!blank.IsNew || (string.IsNullOrWhiteSpace (blank.Name) && string.IsNullOrWhiteSpace (blank.LastName) && blank.Number == null))
					return;
				blank.IsNew = false;
				AddBlankRow ();
			};
			Rows.Add (blank);
		}

		[RelayCommand]
		void RemoveRow (PlayerRow r)
		{
			if (!r.IsNew)
				Rows.Remove (r);
		}

		/// <summary>Plantilla escrita o pegada: un jugador por línea («dorsal nombre apellidos», «(P)» para el portero).</summary>
		[ObservableProperty] string rosterText;

		/// <summary>Sustituye los jugadores por los de la lista pegada; conserva la foto de los dorsales que siguen.
		/// Los equipos nuevos traían «Jugador 1…20» y había que renombrarlos uno a uno.</summary>
		[RelayCommand]
		void ApplyRoster ()
		{
			var parsed = ParseRoster (RosterText, out string error);
			if (error != null) {
				Message = error;
				return;
			}
			var old = Rows.Where (r => !r.IsNew && r.Number != null).GroupBy (r => r.Number.Value).ToDictionary (g => g.Key, g => g.First ());
			Rows.Clear ();
			foreach (var p in parsed) {
				old.TryGetValue (p.Number, out var prev);
				Rows.Add (new PlayerRow {
					Player = prev?.Player, Number = p.Number, Name = p.Name, LastName = p.LastName,
					Position = p.Keeper ? Lineups.GOALKEEPER : (prev != null && !prev.IsGoalkeeper ? prev.Position : ""),
					PhotoImage = prev?.PhotoImage, Photo = prev?.Photo
				});
			}
			AddBlankRow ();
			RosterText = null;
			Message = parsed.Count + " jugadores en la lista. Pulse Guardar para conservarlos.";
		}

		public record RosterLine (int Number, string Name, string LastName, bool Keeper);

		public static List<RosterLine> ParseRoster (string text, out string error)
		{
			error = null;
			var list = new List<RosterLine> ();
			var lines = (text ?? "").Replace ("\r", "").Split ('\n');
			for (int i = 0; i < lines.Length; i++) {
				string line = lines [i].Trim ();
				if (line == "")
					continue;
				// Portero: «(P)», «(POR)», «portero» o «guardameta» en cualquier parte de la línea
				bool keeper = System.Text.RegularExpressions.Regex.IsMatch (line, @"\((p|por|pt)\)|\bportero\b|\bguardameta\b",
					System.Text.RegularExpressions.RegexOptions.IgnoreCase);
				line = System.Text.RegularExpressions.Regex.Replace (line, @"\((p|por|pt)\)|\bportero\b|\bguardameta\b", " ",
					System.Text.RegularExpressions.RegexOptions.IgnoreCase);
				var m = System.Text.RegularExpressions.Regex.Match (line, @"^\s*(\d{1,3})\s*[\.\-;,:\t]?\s*(.+)$");
				if (!m.Success) {
					error = "Línea " + (i + 1) + ": falta el dorsal al principio («" + lines [i].Trim () + "»).";
					return null;
				}
				var words = m.Groups [2].Value.Split (new [] { ' ', '\t', ';', ',' }, StringSplitOptions.RemoveEmptyEntries);
				if (words.Length == 0) {
					error = "Línea " + (i + 1) + ": falta el nombre.";
					return null;
				}
				int number = int.Parse (m.Groups [1].Value);
				if (list.Any (x => x.Number == number)) {
					error = "El dorsal " + number + " está repetido.";
					return null;
				}
				list.Add (new RosterLine (number, words [0], string.Join (" ", words.Skip (1)), keeper));
			}
			if (list.Count == 0)
				error = "La lista está vacía.";
			return error == null ? list : null;
		}

		protected override string ApplyRows ()
		{
			var rows = Rows.Where (r => !r.IsNew && !(r.Player == null && r.Number == null && string.IsNullOrWhiteSpace (r.Name) && string.IsNullOrWhiteSpace (r.LastName))).ToList ();
			foreach (var r in rows.Where (r => string.IsNullOrWhiteSpace (r.Name) && !string.IsNullOrWhiteSpace (r.LastName))) {
				r.Name = r.LastName;
				r.LastName = "";
			}
			var noName = rows.FirstOrDefault (r => string.IsNullOrWhiteSpace (r.Name));
			if (noName != null)
				return "Hay un jugador sin nombre" + (noName.Number == null ? "." : " (dorsal " + noName.Number + ").");
			var noNumber = rows.FirstOrDefault (r => r.Number == null);
			if (noNumber != null)
				return "Falta el dorsal de «" + noNumber.Name.Trim () + "».";
			var dup = rows.GroupBy (r => r.Number).FirstOrDefault (g => g.Count () > 1);
			if (dup != null)
				return "El dorsal " + dup.Key + " está repetido.";
			current.TeamName = TeamName?.Trim ();
			current.Shield = shieldImage;
			current.List = rows.Select (r => {
				var p = r.Player ?? (r.Player = new Player { Playing = true });
				p.Number = (int)r.Number;
				p.Name = r.Name.Trim ();
				p.LastName = r.LastName?.Trim () ?? "";
				p.Position = r.Position?.Trim () ?? "";
				p.Photo = r.PhotoImage;
				return p;
			}).ToList ();
			return null;
		}

		protected override void SaveCurrent () => services.Teams.Update (current);

		protected override void CreateNew (string name)
		{
			var t = Team.DefaultTemplate (0);
			t.Name = name;
			t.TeamName = name;
			t.Static = false;
			services.Teams.Save (t);
		}
	}
}
