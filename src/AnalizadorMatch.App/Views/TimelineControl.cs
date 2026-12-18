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
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Media;
using AnalizadorMatch.App.ViewModels;
using AnalizadorMatch.Core.Store;

namespace AnalizadorMatch.App.Views
{
	/// <summary>
	/// Línea temporal: regla, pista única con todos los eventos al mismo nivel, bloques coloreados con el nombre de su categoría y cabezal.
	/// Se dibuja directamente (rápido con miles de eventos). Clic = mover el vídeo.
	/// </summary>
	public class TimelineControl : Control
	{
		public const double RULER = 22, ROW = 32;

		/// <summary>true: solo la regla de tiempos (fija arriba); false: solo los niveles de eventos.</summary>
		public bool IsRuler { get; set; }

		public static readonly StyledProperty<double> DurationProperty = AvaloniaProperty.Register<TimelineControl, double> (nameof (Duration), 1);
		public static readonly StyledProperty<double> PositionProperty = AvaloniaProperty.Register<TimelineControl, double> (nameof (Position), defaultBindingMode: BindingMode.TwoWay);
		/// <summary>Píxeles por segundo.</summary>
		public static readonly StyledProperty<double> ZoomProperty = AvaloniaProperty.Register<TimelineControl, double> (nameof (Zoom), 4);
		public static readonly StyledProperty<IList<TrackViewModel>> TracksProperty = AvaloniaProperty.Register<TimelineControl, IList<TrackViewModel>> (nameof (Tracks));
		public static readonly StyledProperty<TimelineEvent> SelectedProperty = AvaloniaProperty.Register<TimelineControl, TimelineEvent> (nameof (Selected), defaultBindingMode: BindingMode.TwoWay);
		public static readonly StyledProperty<int> VersionProperty = AvaloniaProperty.Register<TimelineControl, int> (nameof (Version));

		static TimelineControl ()
		{
			AffectsRender<TimelineControl> (PositionProperty, TracksProperty, VersionProperty, SelectedProperty);
			AffectsMeasure<TimelineControl> (DurationProperty, ZoomProperty, TracksProperty, VersionProperty);
		}

		public double Duration { get => GetValue (DurationProperty); set => SetValue (DurationProperty, value); }
		public double Position { get => GetValue (PositionProperty); set => SetValue (PositionProperty, value); }
		public double Zoom { get => GetValue (ZoomProperty); set => SetValue (ZoomProperty, value); }
		public TimelineEvent Selected { get => GetValue (SelectedProperty); set => SetValue (SelectedProperty, value); }
		public IList<TrackViewModel> Tracks { get => GetValue (TracksProperty); set => SetValue (TracksProperty, value); }
		/// <summary>Se incrementa al añadir eventos para redibujar.</summary>
		public int Version { get => GetValue (VersionProperty); set => SetValue (VersionProperty, value); }

		double X (double ms) => ms / 1000 * Zoom;

		protected override Size MeasureOverride (Size available) =>
			new Size (X (Duration) + 40, IsRuler ? RULER : ROW * Math.Max (1, Tracks?.Count ?? 0));

		static readonly IBrush rowA = Brush.Parse ("#222222"), rowB = Brush.Parse ("#1F1F1F"), text2 = Brush.Parse ("#999999");
		static readonly IPen tick = new Pen (Brush.Parse ("#3B3B3B"), 1), playhead = new Pen (Brush.Parse ("#4784CF"), 1), outline = new Pen (Brush.Parse ("#55000000"), 1);
		static readonly Typeface bold = new Typeface (FontFamily.Default, FontStyle.Normal, FontWeight.SemiBold);
		static readonly IBrush dark = Brush.Parse ("#101010");
		static readonly IPen selected = new Pen (Brushes.White, 2);
		static readonly Typeface mono = new Typeface ("Cascadia Mono, Consolas, DejaVu Sans Mono, monospace");

		/// <summary>Tramo horizontal visible (solo se dibuja eso: partidos largos con mucho zoom).</summary>
		(double, double) Visible ()
		{
			var sv = Avalonia.VisualTree.VisualExtensions.FindAncestorOfType<ScrollViewer> (this);
			return sv == null || sv.Viewport.Width <= 0 ? (0, Bounds.Width) : (sv.Offset.X, sv.Offset.X + sv.Viewport.Width);
		}

		public override void Render (DrawingContext dc)
		{
			var (v0, v1) = Visible ();
			double w = Bounds.Width;
			if (IsRuler) {
				dc.FillRectangle (Brush.Parse ("#222222"), new Rect (v0, 0, v1 - v0, RULER));
				dc.DrawLine (tick, new Point (v0, RULER - 0.5), new Point (v1, RULER - 0.5));
				// Marcas cada 5 s a 1 min según el zoom (≥ 80 px entre etiquetas)
				double step = 5;
				foreach (double s in new double[] { 5, 10, 15, 30, 60, 120, 300, 600 }) {
					step = s;
					if (s * Zoom >= 80)
						break;
				}
				for (double s = Math.Max (0, Math.Floor (v0 / Zoom / step - 1) * step); s * 1000 <= Duration && X (s * 1000) <= v1; s += step) {
					double x = Math.Round (X (s * 1000)) + 0.5;
					dc.DrawLine (tick, new Point (x, RULER - 6), new Point (x, RULER));
					var t = TimeSpan.FromSeconds (s);
					var ft = new FormattedText (string.Format ("{0:00}:{1:00}:{2:00}", (int)t.TotalHours, t.Minutes, t.Seconds),
						CultureInfo.InvariantCulture, FlowDirection.LeftToRight, mono, 10, text2);
					dc.DrawText (ft, new Point (x + 2, 3));
				}
			} else
				DrawLanes (dc, v0, v1);
			double px = Math.Round (X (Position)) + 0.5;
			dc.DrawLine (playhead, new Point (px, 0), new Point (px, Bounds.Height));
		}

		void DrawLanes (DrawingContext dc, double v0, double v1)
		{
			int rows = Math.Max (1, Tracks?.Count ?? 0);
			for (int i = 0; i < rows; i++)
				dc.FillRectangle (i % 2 == 0 ? rowA : rowB, new Rect (v0, i * ROW, v1 - v0, ROW));
			if (Tracks != null) {
				for (int i = 0; i < Tracks.Count; i++) {
					double y = i * ROW;
					foreach (var e in Tracks [i].Events) {
						if (X (e.Stop.MSeconds) < v0 || X (e.Start.MSeconds) > v1)
							continue;
						var (hex, name) = Tracks [i].Labels [e];
						var c = Color.Parse (hex);
						var r = new Rect (X (e.Start.MSeconds), y + 3, Math.Max (3, X (e.Stop.MSeconds) - X (e.Start.MSeconds)), ROW - 6);
						dc.DrawRectangle (new SolidColorBrush (c), e == dragging || e == Selected ? selected : outline, r, 3, 3);
						if (r.Width > 24) {
							bool light = 0.299 * c.R + 0.587 * c.G + 0.114 * c.B > 150;
							var ft = new FormattedText (name, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, bold, 12, light ? dark : Brushes.White) {
								MaxTextWidth = r.Width - 8, MaxLineCount = 1, Trimming = TextTrimming.CharacterEllipsis };
							using (dc.PushClip (r))
								dc.DrawText (ft, new Point (r.X + 4, r.Y + (r.Height - ft.Height) / 2));
						}
					}
				}
			}
		}

		/// <summary>Doble clic en un evento: reproducirlo.</summary>
		public event Action<TimelineEvent> EventActivated;

		/// <summary>Se lanza al soltar un evento movido o redimensionado.</summary>
		public event Action<TimelineEvent, int, int> EventEdited;  // evento, inicio y fin anteriores

		enum Drag { None, Seek, Move, StartEdge, StopEdge }

		const double EDGE = 5, MIN_MS = 200;
		Drag mode;
		TimelineEvent dragging;
		double grabX, origStart, origStop;
		bool moved;

		/// <summary>Evento bajo el puntero y si está sobre uno de sus bordes.</summary>
		(TimelineEvent, Drag) HitTest (Point p)
		{
			if (Tracks == null || IsRuler)
				return (null, Drag.Seek);
			int row = (int)(p.Y / ROW);
			if (row >= Tracks.Count)
				return (null, Drag.Seek);
			for (int k = Tracks [row].Events.Count - 1; k >= 0; k--) { // el de encima primero
				var e = Tracks [row].Events [k];
				double x0 = X (e.Start.MSeconds), x1 = X (e.Stop.MSeconds);
				if (p.X < x0 - EDGE || p.X > x1 + EDGE)
					continue;
				if (Math.Abs (p.X - x0) <= EDGE)
					return (e, Drag.StartEdge);
				if (Math.Abs (p.X - x1) <= EDGE)
					return (e, Drag.StopEdge);
				return (e, Drag.Move);
			}
			return (null, Drag.Seek);
		}

		protected override void OnPointerPressed (PointerPressedEventArgs e)
		{
			base.OnPointerPressed (e);
			Point p = e.GetPosition (this);
			(dragging, mode) = HitTest (p);
			if (!IsRuler)
				Selected = dragging;
			if (dragging != null && e.ClickCount == 2) {
				EventActivated?.Invoke (dragging);
				dragging = null;
				mode = Drag.None;
				return;
			}
			grabX = p.X;
			moved = false;
			if (dragging != null) {
				origStart = dragging.Start.MSeconds;
				origStop = dragging.Stop.MSeconds;
			} else {
				Seek (p.X);
			}
			e.Pointer.Capture (this);
			InvalidateVisual ();
		}

		protected override void OnPointerMoved (PointerEventArgs e)
		{
			base.OnPointerMoved (e);
			Point p = e.GetPosition (this);
			if (e.Pointer.Captured != this) {
				var (_, over) = HitTest (p);
				Cursor = over == Drag.StartEdge || over == Drag.StopEdge ? new Cursor (StandardCursorType.SizeWestEast) :
					over == Drag.Move ? new Cursor (StandardCursorType.Hand) : Cursor.Default;
				return;
			}
			if (mode == Drag.Seek) {
				Seek (p.X);
				return;
			}
			double delta = (p.X - grabX) / Zoom * 1000;
			moved |= Math.Abs (p.X - grabX) > 2;
			ApplyDrag (dragging, mode, origStart, origStop, delta, Duration);
			InvalidateVisual ();
		}

		/// <summary>Mueve o redimensiona respetando 0, la duración y una longitud mínima.</summary>
		internal static void ApplyDrag (TimelineEvent e, Enum m, double start, double stop, double delta, double duration)
		{
			double s = start, t = stop;
			switch ((Drag)m) {
			case Drag.Move:
				delta = Math.Max (-start, Math.Min (duration - stop, delta));
				s = start + delta;
				t = stop + delta;
				break;
			case Drag.StartEdge:
				s = Math.Max (0, Math.Min (stop - MIN_MS, start + delta));
				break;
			case Drag.StopEdge:
				t = Math.Min (duration, Math.Max (start + MIN_MS, stop + delta));
				break;
			}
			e.Start = new AnalizadorMatch.Core.Store.Time ((int)s);
			e.Stop = new AnalizadorMatch.Core.Store.Time ((int)t);
		}

		protected override void OnPointerReleased (PointerReleasedEventArgs e)
		{
			base.OnPointerReleased (e);
			if (dragging != null) {
				if (moved)
					EventEdited?.Invoke (dragging, (int)origStart, (int)origStop);
				else
					Position = dragging.Start.MSeconds; // clic sin arrastrar: ir al evento
			}
			dragging = null;
			mode = Drag.None;
			e.Pointer.Capture (null);
			InvalidateVisual ();
		}

		/// <summary>Para pruebas: simula arrastrar el evento en la pista indicada.</summary>
		internal void DragForTest (TimelineEvent e, string what, double deltaMs)
		{
			Drag d = what == "move" ? Drag.Move : what == "start" ? Drag.StartEdge : Drag.StopEdge;
			int s0 = e.Start.MSeconds, t0 = e.Stop.MSeconds;
			ApplyDrag (e, d, s0, t0, deltaMs, Duration);
			EventEdited?.Invoke (e, s0, t0);
		}

		void Seek (double x) => Position = Math.Max (0, Math.Min (Duration, x / Zoom * 1000));
	}
}
