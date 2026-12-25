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
using System.Globalization;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Futsal5Lab.App.ViewModels;

namespace Futsal5Lab.App.Views
{
	/// <summary>Barras por partido de uno o dos datos, con el valor encima y la media del primero en línea discontinua.</summary>
	public class EvolutionChart : Control
	{
		public static readonly StyledProperty<IReadOnlyList<EvolutionBar>> BarsProperty =
			AvaloniaProperty.Register<EvolutionChart, IReadOnlyList<EvolutionBar>> (nameof (Bars));

		public static readonly IBrush BrushA = Brush.Parse ("#19C3AC"), BrushB = Brush.Parse ("#D99A3D");
		static readonly IBrush text = Brush.Parse ("#E5E5E5"), text2 = Brush.Parse ("#999999"), axis = Brush.Parse ("#3B3B3B");
		const double SLOT = 92, TOP = 20, BOTTOM = 36;

		static EvolutionChart ()
		{
			AffectsRender<EvolutionChart> (BarsProperty);
			AffectsMeasure<EvolutionChart> (BarsProperty);
		}

		public IReadOnlyList<EvolutionBar> Bars { get => GetValue (BarsProperty); set => SetValue (BarsProperty, value); }

		// Ancho fijo por partido: con muchos, la gráfica se desplaza en vez de amontonar los nombres
		protected override Size MeasureOverride (Size available) =>
			new Size ((Bars?.Count ?? 0) * SLOT, double.IsInfinity (available.Height) ? 190 : available.Height);

		static FormattedText Text (string s, IBrush b, double size = 11) =>
			new FormattedText (s, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, Typeface.Default, size, b) {
				MaxTextWidth = SLOT - 6, MaxLineCount = 1, Trimming = TextTrimming.CharacterEllipsis
			};

		public override void Render (DrawingContext ctx)
		{
			var bars = Bars;
			if (bars == null || bars.Count == 0)
				return;
			double max = Math.Max (1, bars.Max (b => Math.Max (b.A, b.B ?? 0)));
			double bottom = Bounds.Height - BOTTOM, h = Math.Max (1, bottom - TOP), width = bars.Count * SLOT;
			double Y (double v) => bottom - h * v / max;
			for (int i = 0; i < bars.Count; i++) {
				var b = bars [i];
				double center = i * SLOT + SLOT / 2, bw = b.B == null ? 34 : 26;
				if (b.B is int second) {
					Bar (ctx, center - bw - 1, bw, b.A, Y (b.A), bottom, BrushA);
					Bar (ctx, center + 1, bw, second, Y (second), bottom, BrushB);
				} else
					Bar (ctx, center - bw / 2, bw, b.A, Y (b.A), bottom, BrushA);
				var lines = b.Label.Split ('\n');
				for (int l = 0; l < lines.Length; l++) {
					var t = Text (lines [l], l == 0 ? text : text2);
					ctx.DrawText (t, new Point (center - t.Width / 2, bottom + 3 + l * 15));
				}
			}
			ctx.DrawLine (new Pen (axis), new Point (0, bottom), new Point (width, bottom));
			if (bars.Count > 1) {
				double avg = Y (bars.Average (b => b.A));
				ctx.DrawLine (new Pen (BrushA, 1, new DashStyle (new double [] { 4, 4 }, 0)), new Point (0, avg), new Point (width, avg));
			}
		}

		static void Bar (DrawingContext ctx, double x, double w, int value, double y, double bottom, IBrush brush)
		{
			ctx.FillRectangle (brush, new Rect (x, y, w, Math.Max (0, bottom - y)));
			var t = Text (value.ToString (), text, 12);
			ctx.DrawText (t, new Point (x + (w - t.Width) / 2, y - 17));
		}
	}
}
