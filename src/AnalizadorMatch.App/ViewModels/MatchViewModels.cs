//
//  Copyright (C) 2026 AnalizadorMatch contributors
//
//  This program is free software; you can redistribute it and/or modify
//  it under the terms of the GNU General Public License as published by
//  the Free Software Foundation; either version 3 of the License, or
//  (at your option) any later version.
//
using System;
using System.Collections.Generic;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using AnalizadorMatch.Core.Store;
using AnalizadorMatch.Core.Store.Templates;

namespace AnalizadorMatch.App.ViewModels
{
	public partial class PlayerChip : ObservableObject
	{
		public Player Player { get; set; }
		public string Label => Player.Number.ToString ();
		public string Tip => (Player.Name + " " + Player.LastName).Trim () + (string.IsNullOrEmpty (Player.Position) ? "" : " · " + Player.Position);
		[ObservableProperty] bool isOn;
		Avalonia.Media.Imaging.Bitmap photo;
		bool photoLoaded;
		/// <summary>Foto del jugador para la ayuda emergente (se decodifica la primera vez que se muestra).</summary>
		public Avalonia.Media.Imaging.Bitmap Photo {
			get {
				if (!photoLoaded) {
					photoLoaded = true;
					photo = Images.ToBitmap (Player.Photo);
				}
				return photo;
			}
		}
	}

	/// <summary>
	/// Jugadores en pista (panel lateral: quinteto según la posición del vídeo) y jugadores del evento (capa del campo:
	/// solo los que estaban en pista en el momento del evento). Los del evento se guardan en TimelineEvent.Players.
	/// </summary>
	public partial class PlayersViewModel : ObservableObject
	{
		readonly Project project;
		readonly Func<TimelineEvent> target;
		readonly Action changed;
		readonly Func<int> now;
		string shown;

		/// <param name="now">Posición del vídeo (ms), para el quinteto en pista.</param>
		public PlayersViewModel (Project project, Func<TimelineEvent> target, Action changed, Func<int> now = null)
		{
			this.project = project;
			this.target = target;
			this.changed = changed;
			this.now = now ?? (() => 0);
			Refresh ();
		}

		/// <summary>false = equipo local, true = visitante.</summary>
		[ObservableProperty] bool visitor;
		/// <summary>Quinteto en pista en la posición del vídeo (panel lateral).</summary>
		[ObservableProperty] List<PlayerChip> chips;
		[ObservableProperty] string targetText;
		[ObservableProperty] bool courtWarning;
		/// <summary>Jugadores que se pueden asignar al evento: los que estaban en pista en su momento.</summary>
		[ObservableProperty] List<PlayerChip> eventChips;
		[ObservableProperty] string eventHeading;
		/// <summary>false en eventos del rival: la capa del campo solo pide dónde ha ocurrido.</summary>
		[ObservableProperty] bool eventPlayersVisible;

		public string LocalName => project.LocalTeamTemplate?.TeamName ?? "Local";
		public string VisitorName => project.VisitorTeamTemplate?.TeamName ?? "Visitante";

		partial void OnVisitorChanged (bool value) => Refresh ();

		public static bool Has (TimelineEvent e, Player p) => e.Players != null && e.Players.Any (x => x.ID == p.ID);

		/// <summary>Al moverse el vídeo: actualiza el quinteto solo si cambia quién está en pista.</summary>
		public void PositionChanged ()
		{
			if (Signature () != shown)
				Refresh ();
		}

		string Signature () => string.Join (",", Lineups.OnCourt (project, Visitor, now ()).Select (x => x.ID));

		public void Refresh ()
		{
			var team = Visitor ? project.VisitorTeamTemplate : project.LocalTeamTemplate;
			var roster = (team?.List ?? new List<Player> ()).OrderBy (p => p.Number).ToList ();

			var court = Lineups.OnCourt (project, Visitor, now ());
			shown = Signature ();
			Chips = roster.Select (p => new PlayerChip { Player = p, IsOn = court.Any (x => x.ID == p.ID) }).ToList ();
			CourtWarning = court.Count != Lineups.ON_COURT;
			TargetText = "En pista: " + court.Count + "/" + Lineups.ON_COURT + " en " + StatRow.Fmt (now ()) +
				" del vídeo. Clic en un jugador: entra o sale (el quinteto inicial, en el saque).";

			var ev = target ();
			if (ev == null) {
				EventChips = new List<PlayerChip> ();
				EventHeading = "Etiquete o seleccione un evento.";
				EventPlayersVisible = false;
				return;
			}
			if (Lineups.IsRival (ev)) {
				EventChips = new List<PlayerChip> ();
				EventHeading = "Evento del rival: marque en el campo dónde ha ocurrido.";
				EventPlayersVisible = false;
				return;
			}
			EventPlayersVisible = true;
			int at = (ev.EventTime ?? ev.Start).MSeconds;
			var onCourt = Lineups.OnCourt (project, Visitor, at);
			var eligible = roster.Where (p => onCourt.Any (x => x.ID == p.ID) || Has (ev, p)).ToList ();
			EventChips = eligible.Select (p => new PlayerChip { Player = p, IsOn = Has (ev, p) }).ToList ();
			EventHeading = eligible.Count == 0
				? "No hay quinteto en pista en " + StatRow.Fmt (at) + ". Marque antes los jugadores en el panel lateral."
				: "¿Quiere asignar un jugador antes de marcar el evento en el mapa?";
		}

		/// <summary>Quinteto: entra o sale el jugador en la posición actual del vídeo (panel lateral).</summary>
		[RelayCommand]
		void Toggle (PlayerChip c)
		{
			Lineups.Toggle (project, Visitor, c.Player, now ());
			changed ();
			Refresh ();
		}

		/// <summary>Asigna o quita un jugador del evento (capa del campo).</summary>
		[RelayCommand]
		void ToggleEvent (PlayerChip c)
		{
			var ev = target ();
			if (ev == null)
				return;
			ev.Players ??= new List<Player> ();
			if (Has (ev, c.Player))
				ev.Players.RemoveAll (x => x.ID == c.Player.ID);
			else
				ev.Players.Add (c.Player);
			c.IsOn = Has (ev, c.Player);
			changed ();
		}
	}

	public partial class PeriodItem : ObservableObject
	{
		public string Name { get; set; }
		[ObservableProperty] string label;
		public IRelayCommand Mark { get; set; }
	}

	/// <summary>
	/// Partes del partido (Project.Periods, formato del Programa A): primer clic marca el
	/// inicio en la posición actual del vídeo, el segundo el final, el tercero vuelve a empezar.
	/// </summary>
	public partial class PeriodsViewModel : ObservableObject
	{
		readonly Project project;
		readonly Func<Time> now;
		readonly Action changed;

		public PeriodsViewModel (Project project, Func<Time> now, Action changed)
		{
			this.project = project;
			this.now = now;
			this.changed = changed;
			if (project.Periods == null)
				project.Periods = new List<Period> ();
			// Un vídeo con una sola parte solo ofrece esa parte
			int part = project.Description?.VideoPart ?? 0;
			var names = part == 1 || part == 2 ? new List<string> { part.ToString () } :
				project.Dashboard?.GamePeriods?.Count > 0 ? project.Dashboard.GamePeriods : new List<string> { "1", "2" };
			Items = names.Select (n => {
				var it = new PeriodItem { Name = n };
				it.Mark = new RelayCommand (() => Mark (it));
				return it;
			}).ToList ();
			Update ();
		}

		public List<PeriodItem> Items { get; }

		public static string Title (string name) => int.TryParse (name, out int n) ? n + "ª parte" : name;

		TimeNode Node (string name) => project.Periods.FirstOrDefault (p => p.Name == name)?.Nodes?.FirstOrDefault ();

		void Mark (PeriodItem it)
		{
			var t = now ();
			var node = Node (it.Name);
			if (node == null || node.Stop != null) {
				project.Periods.RemoveAll (p => p.Name == it.Name);
				project.Periods.Add (new Period { Name = it.Name, Nodes = new List<TimeNode> { new TimeNode { Name = it.Name, Start = t } } });
			} else if (t.MSeconds > node.Start.MSeconds) {
				node.Stop = t;
			} else {
				node.Start = t;
			}
			Update ();
			changed ();
		}

		public void Update ()
		{
			foreach (var it in Items) {
				var n = Node (it.Name);
				it.Label = Title (it.Name) + (n == null ? ": marcar inicio" :
					n.Stop == null ? " ▶ " + StatRow.Fmt (n.Start.MSeconds) + " · marcar fin" :
					" " + StatRow.Fmt (n.Start.MSeconds) + "–" + StatRow.Fmt (n.Stop.MSeconds));
			}
		}

		/// <summary>Parte en la que ocurre un evento (por su momento de etiquetado), o null.</summary>
		public static string PeriodOf (Project project, TimelineEvent e)
		{
			int t = (e.EventTime ?? e.Start).MSeconds;
			foreach (var p in project.Periods ?? new List<Period> ()) {
				var n = p.Nodes?.FirstOrDefault ();
				if (n?.Start != null && t >= n.Start.MSeconds && (n.Stop == null || t <= n.Stop.MSeconds))
					return p.Name;
			}
			return null;
		}
	}

	/// <summary>Punto del campo (fracciones 0–1: X a lo largo, del campo propio al rival; Y a lo ancho) con su color.</summary>
	public class PitchPoint
	{
		public double X { get; set; }
		public double Y { get; set; }
		public string Color { get; set; }
		/// <summary>Evento seleccionado o recién etiquetado: se dibuja más grande.</summary>
		public bool Current { get; set; }
	}

	/// <summary>
	/// Zona del campo del evento seleccionado o del último etiquetado (TimelineEvent.FieldPosition, formato del Programa A).
	/// Se marca tal como se ve en el vídeo; como el equipo local cambia de campo en cada parte, se pregunta hacia dónde
	/// ataca en cada una (ProjectDescription.AttackRight) y la zona se guarda normalizada: X = 1 es siempre la portería
	/// rival, así los mapas de calor juntan bien las dos partes.
	/// </summary>
	public partial class ZoneViewModel : ObservableObject
	{
		readonly Project project;
		readonly Func<TimelineEvent> target;
		readonly Action changed;

		public ZoneViewModel (Project project, Func<TimelineEvent> target, Action changed)
		{
			this.project = project;
			this.target = target;
			this.changed = changed;
			Refresh ();
		}

		[ObservableProperty] List<PitchPoint> marks = new List<PitchPoint> ();
		[ObservableProperty] string zoneText;
		[ObservableProperty] bool hasZone;

		/// <summary>Ventana grande abierta para marcar la zona del evento.</summary>
		[ObservableProperty] bool asking;
		[ObservableProperty] string askTitle;

		/// <summary>Sentido de ataque del local en la parte del evento: "→", "←" o "" si aún no se sabe.</summary>
		[ObservableProperty] string attack = "";
		[ObservableProperty] bool needsSide;
		[ObservableProperty] string sideQuestion;
		[ObservableProperty] bool attacksRight;
		[ObservableProperty] bool attacksLeft;

		string LocalName => project.LocalTeamTemplate?.TeamName ?? "Local";

		/// <summary>Parte del partido a la que pertenece el evento (la del vídeo si aún no ha empezado).</summary>
		int PeriodOf (TimelineEvent ev) =>
			MatchTime.At (project, ((ev?.EventTime ?? ev?.Start)?.MSeconds) ?? 0)?.Period ?? MatchTime.FirstPeriod (project);

		/// <summary>¿El local ataca hacia la derecha (como se ve en el vídeo) en esa parte? Las partes alternan campo.</summary>
		public static bool? AttacksRightIn (Project p, int period)
		{
			var d = p.Description?.AttackRight;
			if (d == null || d.Count == 0)
				return null;
			if (d.TryGetValue (period, out bool r))
				return r;
			var known = d.OrderBy (k => Math.Abs (k.Key - period)).First ();
			return (period - known.Key) % 2 == 0 ? known.Value : !known.Value;
		}

		/// <summary>Abre la ventana grande para el evento seleccionado o el último etiquetado.</summary>
		[RelayCommand]
		public void Ask ()
		{
			var ev = target ();
			if (ev == null)
				return;
			string minute = MatchTime.Minute (project, ev);
			AskTitle = "¿Dónde ha ocurrido? · " + ev.EventType.Name + " · " + (minute != "" ? "min " + minute : StatRow.Fmt ((ev.EventTime ?? ev.Start).MSeconds));
			Refresh ();
			Asking = true;
		}

		/// <summary>Cierra la ventana sin cambiar la zona («Sin zona» o Esc).</summary>
		[RelayCommand]
		void CloseAsk () => Asking = false;

		/// <summary>
		/// Fija hacia dónde ataca el local en la parte del evento ("R" o "L"). Si cambia un sentido ya indicado, las zonas
		/// de esa parte se marcaron con el sentido equivocado y se giran.
		/// </summary>
		[RelayCommand]
		void SetSide (string side)
		{
			var ev = target ();
			int period = PeriodOf (ev);
			bool right = side == "R";
			var before = AttacksRightIn (project, period);
			var d = project.Description.AttackRight ??= new Dictionary<int, bool> ();
			d [period] = right;
			if (before.HasValue && before.Value != right)
				foreach (var e in project.Timeline.Where (e => !(e is StatEvent) && Of (e) != null && PeriodOf (e) == period)) {
					var p = Of (e);
					e.FieldPosition.Points [0] = new AnalizadorMatch.Core.Common.Point (1 - p.X, 1 - p.Y);
				}
			changed ();
			Refresh ();
		}

		/// <summary>
		/// ¿Se marca este evento en el campo? Lo decide la categoría (TagFieldPosition del Programa A). En paneles anteriores
		/// a esta opción, que no marcan ninguna, se usan los eventos de campo de la plantilla de fútbol sala.
		/// </summary>
		public static bool UsesZone (Project p, EventType t)
		{
			if (t == null || t is SubstitutionEventType)
				return false;
			if (t is AnalysisEventType at && at.TagFieldPosition)
				return true;
			bool flagged = p?.Dashboard?.List?.OfType<AnalysisEventButton> ().Any (b => b.EventType?.TagFieldPosition == true) == true;
			return !flagged && AnalizadorMatch.App.Templates.FutsalTemplate.ZoneEvents.Contains (t.Name);
		}

		static string Hex (EventType t) => t?.Color == null ? null : "#" + t.Color.ToRGBString (false).TrimStart ('#');

		/// <summary>Punto guardado del evento (normalizado: X = 1 portería rival), o null.</summary>
		public static AnalizadorMatch.Core.Common.Point Of (TimelineEvent e) => e?.FieldPosition?.Points?.FirstOrDefault ();

		/// <summary>Zona legible: tercio del campo (propio, medio, rival) y banda (izquierda, centro, derecha según el ataque).</summary>
		public static string Label (double x, double y)
		{
			string third = x < 1 / 3.0 ? "Campo propio" : x < 2 / 3.0 ? "Zona media" : "Campo rival";
			// Atacando hacia la derecha, la banda izquierda queda arriba en el dibujo
			string lane = y < 1 / 3.0 ? "izquierda" : y < 2 / 3.0 ? "centro" : "derecha";
			return third + " · " + lane;
		}

		public void Refresh ()
		{
			var ev = target ();
			int period = PeriodOf (ev);
			var right = AttacksRightIn (project, period);
			AttacksRight = right == true;
			AttacksLeft = right == false;
			Attack = right == null ? "" : right.Value ? "→" : "←";
			NeedsSide = right == null;
			SideQuestion = "¿Hacia dónde ataca " + LocalName + " en la " + period + "ª parte?";
			var p = Of (ev);
			HasZone = p != null;
			// Todos los eventos con zona, cada uno con el color de su categoría, dibujados como se ve el campo en esta parte
			// (si aún no se sabe hacia dónde ataca, en el sentido normalizado)
			bool flip = right == false;
			Marks = project.Timeline.Where (e => !(e is StatEvent) && Of (e) != null).OrderBy (e => e == ev).Select (e => {
				var q = Of (e);
				return new PitchPoint { X = flip ? 1 - q.X : q.X, Y = flip ? 1 - q.Y : q.Y, Color = Hex (e.EventType), Current = e == ev };
			}).ToList ();
			ZoneText = ev == null ? "Etiquete o seleccione un evento para marcar dónde ocurrió." :
				p != null ? ev.EventType.Name + ": " + Label (p.X, p.Y) :
				UsesZone (project, ev.EventType) ? "Haga clic en el campo para marcar dónde ocurrió: " + ev.EventType.Name :
				"«" + ev.EventType.Name + "» no se marca en el campo.";
		}

		[RelayCommand]
		void Pick (Avalonia.Point at)
		{
			var ev = target ();
			var right = AttacksRightIn (project, PeriodOf (ev));
			if (ev == null || right == null)
				return;   // primero hay que decir hacia dónde ataca
			ev.FieldPosition = new AnalizadorMatch.Core.Common.Coordinates ();
			ev.FieldPosition.Points.Add (right.Value ? new AnalizadorMatch.Core.Common.Point (at.X, at.Y) : new AnalizadorMatch.Core.Common.Point (1 - at.X, 1 - at.Y));
			changed ();
			Refresh ();
			Asking = false;
		}

		[RelayCommand]
		void Clear ()
		{
			var ev = target ();
			if (ev?.FieldPosition == null)
				return;
			ev.FieldPosition = null;
			changed ();
			Refresh ();
			Asking = false;
		}
	}
}
