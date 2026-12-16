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
using System.Windows.Input;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using AnalizadorMatch.App.ViewModels;

namespace AnalizadorMatch.App.Views
{
	/// <summary>
	/// Campo de fútbol sala (40×20 m) visto desde arriba, con el ataque del equipo propio hacia la derecha.
	/// Muestra puntos (fracciones 0–1 de largo y ancho), opcionalmente como mapa de calor, y al hacer clic
	/// ejecuta PickCommand con el punto elegido.
	/// </summary>
	public class PitchControl : Control
	{
		public static readonly StyledProperty<IReadOnlyList<PitchPoint>> PointsProperty =
			AvaloniaProperty.Register<PitchControl, IReadOnlyList<PitchPoint>> (nameof (Points));
		public static readonly StyledProperty<bool> HeatProperty = AvaloniaProperty.Register<PitchControl, bool> (nameof (Heat));
		public static readonly StyledProperty<ICommand> PickCommandProperty = AvaloniaProperty.Register<PitchControl, ICommand> (nameof (PickCommand));
		/// <summary>Sentido de ataque del equipo local que se indica en el dibujo: "→", "←" o vacío.</summary>
		public static readonly StyledProperty<string> AttackProperty = AvaloniaProperty.Register<PitchControl, string> (nameof (Attack));

		static PitchControl ()
		{
			AffectsRender<PitchControl> (PointsProperty, HeatProperty, AttackProperty);
		}

		public IReadOnlyList<PitchPoint> Points { get => GetValue (PointsProperty); set => SetValue (PointsProperty, value); }
		public bool Heat { get => GetValue (HeatProperty); set => SetValue (HeatProperty, value); }
		public ICommand PickCommand { get => GetValue (PickCommandProperty); set => SetValue (PickCommandProperty, value); }
		public string Attack { get => GetValue (AttackProperty); set => SetValue (AttackProperty, value); }

		/// <summary>Rectángulo del terreno de juego dentro del control (proporción 2:1, con sitio para las porterías).</summary>
		public Rect Field {
			get {
				// Margen para las porterías (1 m de fondo, ~1/40 del ancho)
				double margin = Math.Max (8, Bounds.Width * 0.03), w = Math.Max (0, Bounds.Width - 2 * margin), h = Math.Max (0, Bounds.Height - 2 * margin);
				double fw = Math.Min (w, 2 * h), fh = fw / 2;
				return new Rect ((Bounds.Width - fw) / 2, (Bounds.Height - fh) / 2, fw, fh);
			}
		}

		protected override void OnPointerPressed (PointerPressedEventArgs e)
		{
			base.OnPointerPressed (e);
			var f = Field;
			var p = e.GetPosition (this);
			if (PickCommand == null || f.Width <= 0 || !f.Inflate (4).Contains (p))
				return;
			var at = new Point (Math.Clamp ((p.X - f.X) / f.Width, 0, 1), Math.Clamp ((p.Y - f.Y) / f.Height, 0, 1));
			if (PickCommand.CanExecute (at))
				PickCommand.Execute (at);
			e.Handled = true;
		}

		public override void Render (DrawingContext ctx)
		{
			var f = Field;
			if (f.Width <= 0)
				return;
			double m = f.Width / 40;   // píxeles por metro
			var line = new Pen (new SolidColorBrush (Color.FromArgb (235, 250, 247, 240)), Math.Max (1, m * 0.09));
			ctx.FillRectangle (new SolidColorBrush (Color.Parse ("#5E4128")), new Rect (Bounds.Size));
			DrawParquet (ctx, f, m);
			ctx.DrawRectangle (line, f);
			ctx.DrawLine (line, new Point (f.Center.X, f.Top), new Point (f.Center.X, f.Bottom));
			ctx.DrawEllipse (null, line, f.Center, 3 * m, 3 * m);
			foreach (bool left in new [] { true, false }) {
				double gx = left ? f.Left : f.Right, dir = left ? 1 : -1;
				// Área de 6 m: dos cuartos de círculo desde los postes unidos por una recta
				var geo = new StreamGeometry ();
				using (var g = geo.Open ()) {
					g.BeginFigure (new Point (gx, f.Center.Y - 1.5 * m - 6 * m), false);
					g.ArcTo (new Point (gx + dir * 6 * m, f.Center.Y - 1.5 * m), new Size (6 * m, 6 * m), 0, false, left ? SweepDirection.Clockwise : SweepDirection.CounterClockwise);
					g.LineTo (new Point (gx + dir * 6 * m, f.Center.Y + 1.5 * m));
					g.ArcTo (new Point (gx, f.Center.Y + 1.5 * m + 6 * m), new Size (6 * m, 6 * m), 0, false, left ? SweepDirection.Clockwise : SweepDirection.CounterClockwise);
					g.EndFigure (false);
				}
				ctx.DrawGeometry (null, line, geo);
				ctx.DrawRectangle (line, new Rect (left ? gx - m : gx, f.Center.Y - 1.5 * m, m, 3 * m));
				ctx.DrawEllipse (line.Brush, null, new Point (gx + dir * 6 * m, f.Center.Y), 1.2, 1.2);
				ctx.DrawEllipse (line.Brush, null, new Point (gx + dir * 10 * m, f.Center.Y), 1.2, 1.2);
			}
			// Sentido de ataque del local, si se conoce
			string label = Attack == "→" ? "ataque →" : Attack == "←" ? "← ataque" : null;
			var arrow = label == null ? null : new FormattedText (label, System.Globalization.CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
				Typeface.Default, Math.Max (9, m * 0.9), new SolidColorBrush (Color.FromArgb (170, 255, 255, 255)));
			if (arrow != null && f.Height > 120)
				ctx.DrawText (arrow, new Point (Attack == "→" ? f.Right - arrow.Width - m : f.Left + m, f.Bottom - arrow.Height - 0.4 * m));
			var pts = Points;
			if (pts == null)
				return;
			foreach (var p in pts) {
				var c = Color.TryParse (p.Color ?? "", out var cc) ? cc : Color.Parse ("#E8A33D");
				var at = new Point (f.X + p.X * f.Width, f.Y + p.Y * f.Height);
				if (Heat) {
					// Cada evento suma una mancha suave: donde se acumulan, el color se intensifica
					double r = 3.5 * m;
					var brush = new RadialGradientBrush {
						GradientStops = { new GradientStop (Color.FromArgb (130, c.R, c.G, c.B), 0), new GradientStop (Color.FromArgb (0, c.R, c.G, c.B), 1) }
					};
					ctx.DrawEllipse (brush, null, at, r, r);
					ctx.DrawEllipse (new SolidColorBrush (c), new Pen (Brushes.White, 0.8), at, 2.5, 2.5);
				} else {
					// Todos los registros en pequeño; el evento actual, grande y con borde blanco
					double r = p.Current ? Math.Max (5, m * 0.55) : Math.Max (3, m * 0.3);
					ctx.DrawEllipse (new SolidColorBrush (Color.FromArgb (90, 0, 0, 0)), null, at + new Point (1, 1.5), r, r);
					ctx.DrawEllipse (new SolidColorBrush (c), new Pen (p.Current ? Brushes.White : new SolidColorBrush (Color.FromArgb (200, 255, 255, 255)), p.Current ? 2 : 0.8), at, r, r);
				}
			}
		}

		static readonly Color[] WOOD = {
			Color.Parse ("#C9955F"), Color.Parse ("#C28D57"), Color.Parse ("#CF9C66"), Color.Parse ("#C69159"), Color.Parse ("#CB985F"), Color.Parse ("#BF8A52")
		};

		/// <summary>Parqué: tablas a lo largo del campo de ~0,8 m de ancho, con juntas escalonadas y tonos de madera alternos.</summary>
		static void DrawParquet (DrawingContext ctx, Rect f, double m)
		{
			using (ctx.PushClip (f)) {
				double row = 0.8 * m, board = 4.5 * m;
				int r = 0;
				for (double y = f.Top; y < f.Bottom; y += row, r++) {
					double offset = (r * 1.7 % 4.5) * m;
					int k = 0;
					for (double x = f.Left - offset; x < f.Right; x += board, k++) {
						var c = WOOD [(r * 7 + k * 3) % WOOD.Length];
						ctx.FillRectangle (new SolidColorBrush (c), new Rect (x, y, board, row));
						// Junta entre tablas
						ctx.DrawLine (new Pen (new SolidColorBrush (Color.FromArgb (45, 60, 30, 10)), 0.6), new Point (x, y), new Point (x, y + row));
					}
					ctx.DrawLine (new Pen (new SolidColorBrush (Color.FromArgb (40, 60, 30, 10)), 0.6), new Point (f.Left, y), new Point (f.Right, y));
				}
				// Barniz: brillo suave en el centro
				ctx.FillRectangle (new RadialGradientBrush {
					GradientStops = { new GradientStop (Color.FromArgb (40, 255, 240, 210), 0), new GradientStop (Color.FromArgb (0, 255, 240, 210), 1) }
				}, f);
			}
		}
	}
}
