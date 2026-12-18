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
using SkiaSharp;

namespace AnalizadorMatch.App.Export
{
	/// <summary>Una barra: etiqueta, valor, color y texto del valor (si no es el número tal cual).</summary>
	public readonly record struct ChartBar (string Label, double Value, string Color, string Text = null);

	/// <summary>
	/// Gráficos de barras horizontales para el Excel, dibujados con SkiaSharp y guardados como PNG.
	/// Todos tienen el mismo ancho (<see cref="WIDTH"/>) y una altura proporcional al número de barras.
	/// </summary>
	public static class ChartRenderer
	{
		public const int WIDTH = 720;
		const int TOP = 64, ROW = 36, LABEL_W = 200, PAD = 24;
		static readonly SKColor INK = SKColor.Parse ("#0F172A"), MUTED = SKColor.Parse ("#475569"), GRID = SKColor.Parse ("#E2E8F0");

		/// <summary>Barras de un solo conjunto (categorías, minutos por jugador…).</summary>
		public static byte[] Bars (string title, IReadOnlyList<ChartBar> bars)
		{
			int height = TOP + bars.Count * ROW + PAD;
			return Draw (title, height, c => {
				double max = Math.Max (1, bars.Max (b => b.Value));
				for (int i = 0; i < bars.Count; i++) {
					var b = bars [i];
					float y = TOP + i * ROW;
					DrawLabel (c, b.Label, y, ROW);
					DrawBar (c, y, ROW, b.Value / max, b.Color, b.Text ?? FormatNumber (b.Value), 22);
				}
			});
		}

		/// <summary>Dos barras por etiqueta (p. ej. nuestro equipo frente al rival). Un valor nulo se muestra como «—».</summary>
		public static byte[] Compare (string title, IReadOnlyList<string> labels, IReadOnlyList<double?> ours, IReadOnlyList<double?> theirs,
			string nameOurs, string nameTheirs)
		{
			const int pair = 30, gap = 22;
			int height = TOP + 26 + labels.Count * (2 * pair + gap) + PAD;
			return Draw (title, height, c => {
				double max = Math.Max (1, Math.Max (ours.Max (v => v ?? 0), theirs.Max (v => v ?? 0)));
				DrawLegend (c, nameOurs, nameTheirs);
				for (int i = 0; i < labels.Count; i++) {
					float y = TOP + 26 + i * (2 * pair + gap);
					DrawLabel (c, labels [i], y, 2 * pair);
					DrawBar (c, y, pair, (ours [i] ?? 0) / max, "#1E293B", ours [i] is double a ? FormatNumber (a) : "—", 14);
					DrawBar (c, y + pair, pair, (theirs [i] ?? 0) / max, "#94A3B8", theirs [i] is double b ? FormatNumber (b) : "—", 14);
				}
			});
		}

		static byte[] Draw (string title, int height, Action<SKCanvas> body)
		{
			var info = new SKImageInfo (WIDTH, height, SKColorType.Rgba8888, SKAlphaType.Premul);
			using var surface = SKSurface.Create (info);
			var c = surface.Canvas;
			c.Clear (SKColors.White);
			using var titleFont = new SKFont (SKTypeface.Default, 22) { Embolden = true };
			using var ink = new SKPaint { Color = INK, IsAntialias = true };
			c.DrawText (title, PAD, 40, SKTextAlign.Left, titleFont, ink);
			using var rule = new SKPaint { Color = GRID, StrokeWidth = 1 };
			c.DrawLine (PAD, 52, WIDTH - PAD, 52, rule);
			body (c);
			using var image = surface.Snapshot ();
			using var data = image.Encode (SKEncodedImageFormat.Png, 100);
			return data.ToArray ();
		}

		static void DrawLabel (SKCanvas c, string text, float y, float rowH)
		{
			using var font = new SKFont (SKTypeface.Default, 15);
			using var paint = new SKPaint { Color = MUTED, IsAntialias = true };
			string fitted = text;
			while (font.MeasureText (fitted) > LABEL_W - 10 && fitted.Length > 4)
				fitted = fitted.Substring (0, fitted.Length - 2) + "…";
			c.DrawText (fitted, PAD + LABEL_W - 10 - font.MeasureText (fitted), y + rowH / 2f + 5, SKTextAlign.Left, font, paint);
		}

		static void DrawBar (SKCanvas c, float y, float rowH, double fraction, string color, string valueText, float height)
		{
			float x = PAD + LABEL_W;
			float available = WIDTH - x - PAD - 90;
			float w = (float)Math.Max (0, fraction) * available;
			if (w > 0) {
				using var fill = new SKPaint { Color = SKColor.Parse (color), IsAntialias = true };
				c.DrawRoundRect (x, y + (rowH - height) / 2f, Math.Max (3, w), height, 3, 3, fill);
			}
			using var font = new SKFont (SKTypeface.Default, 14) { Embolden = true };
			using var paint = new SKPaint { Color = INK, IsAntialias = true };
			c.DrawText (valueText, x + w + 8, y + rowH / 2f + 5, SKTextAlign.Left, font, paint);
		}

		static void DrawLegend (SKCanvas c, string nameOurs, string nameTheirs)
		{
			using var font = new SKFont (SKTypeface.Default, 14);
			using var paint = new SKPaint { Color = MUTED, IsAntialias = true };
			float x = PAD + LABEL_W;
			foreach (var (name, color) in new[] { (nameOurs, "#1E293B"), (nameTheirs, "#94A3B8") }) {
				using var sw = new SKPaint { Color = SKColor.Parse (color), IsAntialias = true };
				c.DrawRoundRect (x, 60, 12, 12, 2, 2, sw);
				c.DrawText (name, x + 18, 71, SKTextAlign.Left, font, paint);
				x += 18 + font.MeasureText (name) + 30;
			}
		}

		static string FormatNumber (double v) => Math.Abs (v - Math.Round (v)) < 0.001 ? ((long)Math.Round (v)).ToString () : v.ToString ("0.#");
	}
}
