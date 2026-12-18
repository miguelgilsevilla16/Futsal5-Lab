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
	/// <summary>Evento con posición: coordenadas normalizadas 0–1 (largo, ancho) y color de su categoría.</summary>
	public readonly record struct MapDot (double X, double Y, string Color);

	/// <summary>Entrada de la leyenda: categoría, color y número de eventos.</summary>
	public readonly record struct MapLegend (string Name, string Color, int Count);

	/// <summary>
	/// Mapa del campo tal como se ve en la pantalla (modo manchas): parqué, líneas de la pista de fútbol sala
	/// (40×20 m), una mancha suave y un punto por evento con el color de su categoría, leyenda con recuentos,
	/// resumen y nota de sentido de ataque. Se exporta como PNG (SkiaSharp).
	/// </summary>
	public static class PitchMapRenderer
	{
		public const int WIDTH = 1120, HEIGHT = 740;
		public const string NO_DATA = "Sin datos de posición";
		const string NOTE = "Equipo local atacando siempre hacia la derecha: se juntan las dos partes aunque cambie de campo.";

		const float LEFT = 40, TOP = 100, FIELD_W = 1040, FIELD_H = 520;
		static readonly SKColor FRAME = SKColor.Parse ("#5E4128");
		static readonly SKColor LINE = new SKColor (250, 247, 240);
		static readonly SKColor[] WOOD = {
			SKColor.Parse ("#C9955F"), SKColor.Parse ("#C28D57"), SKColor.Parse ("#CF9C66"),
			SKColor.Parse ("#C69159"), SKColor.Parse ("#CB985F"), SKColor.Parse ("#BF8A52"),
		};

		/// <summary>PNG del mapa. Sin puntos se dibuja la pista con el aviso «Sin datos de posición».</summary>
		public static byte[] Render (string title, IEnumerable<MapDot> dots, IEnumerable<MapLegend> legend, string summary)
		{
			var list = dots?.ToList () ?? new List<MapDot> ();
			var info = new SKImageInfo (WIDTH, HEIGHT, SKColorType.Rgba8888, SKAlphaType.Premul);
			using var surface = SKSurface.Create (info);
			var c = surface.Canvas;
			c.Clear (FRAME);
			var field = new SKRect (LEFT, TOP, LEFT + FIELD_W, TOP + FIELD_H);
			float m = FIELD_W / 40f;   // píxeles por metro

			DrawParquet (c, field, m);
			DrawLines (c, field, m);
			// Recorte al interior de la pista: un halo junto a la banda no debe salirse de las líneas
			c.Save ();
			c.ClipRect (field);
			foreach (var d in list)
				DrawEvent (c, new SKPoint (field.Left + (float)d.X * field.Width, field.Top + (float)d.Y * field.Height), d.Color, m);
			c.Restore ();

			using var text = new SKFont (SKTypeface.Default, 22);
			using var ink = new SKPaint { Color = SKColors.White, IsAntialias = true };
			using var title40 = new SKFont (SKTypeface.Default, 30) { Embolden = true };
			c.DrawText (title ?? "", LEFT, 46, SKTextAlign.Left, title40, ink);
			c.DrawText (summary ?? "", LEFT, 84, SKTextAlign.Left, text, new SKPaint { Color = new SKColor (203, 213, 225), IsAntialias = true });

			if (list.Count == 0)
				DrawPill (c, field, NO_DATA);
			DrawLegend (c, legend, text);
			c.DrawText ("ataque →", field.Right - 10, field.Bottom - 12, SKTextAlign.Right, text, new SKPaint { Color = new SKColor (255, 255, 255, 170), IsAntialias = true });
			c.DrawText (NOTE, LEFT, HEIGHT - 18, SKTextAlign.Left, new SKFont (SKTypeface.Default, 18), new SKPaint { Color = new SKColor (226, 232, 240), IsAntialias = true });

			using var image = surface.Snapshot ();
			using var data = image.Encode (SKEncodedImageFormat.Png, 100);
			return data.ToArray ();
		}

		/// <summary>Parqué: tablas a lo largo del campo, con juntas y tonos alternos, como en la pantalla.</summary>
		static void DrawParquet (SKCanvas c, SKRect f, float m)
		{
			float row = 0.8f * m, board = 4.5f * m;
			c.Save ();
			c.ClipRect (f);
			int r = 0;
			using var fill = new SKPaint { IsAntialias = false };
			using var seam = new SKPaint { Color = new SKColor (60, 30, 10, 45), StrokeWidth = 1 };
			for (float y = f.Top; y < f.Bottom; y += row, r++) {
				float offset = (r * 1.7f % 4.5f) * m;
				int k = 0;
				for (float x = f.Left - offset; x < f.Right; x += board, k++) {
					fill.Color = WOOD [(r * 7 + k * 3) % WOOD.Length];
					c.DrawRect (x, y, board, row, fill);
					c.DrawLine (x, y, x, y + row, seam);
				}
				c.DrawLine (f.Left, y, f.Right, y, new SKPaint { Color = new SKColor (60, 30, 10, 40), StrokeWidth = 1 });
			}
			c.Restore ();
		}

		/// <summary>Líneas de la pista: contorno, medio campo, círculo central, áreas de 6 m y puntos de penalti.</summary>
		static void DrawLines (SKCanvas c, SKRect f, float m)
		{
			using var line = new SKPaint { Color = LINE, IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = Math.Max (2, m * 0.09f) };
			using var spot = new SKPaint { Color = LINE, IsAntialias = true };
			c.DrawRect (f, line);
			c.DrawLine (f.MidX, f.Top, f.MidX, f.Bottom, line);
			c.DrawCircle (f.MidX, f.MidY, 3 * m, line);
			foreach (bool left in new[] { true, false }) {
				float gx = left ? f.Left : f.Right, dir = left ? 1 : -1;
				// Área: dos cuartos de círculo de 6 m unidos por una recta paralela a la línea de fondo
				using var area = new SKPath ();
				area.MoveTo (gx, f.MidY - 1.5f * m - 6 * m);
				area.ArcTo (new SKRect (gx - 6 * m, f.MidY - 1.5f * m - 6 * m, gx + 6 * m, f.MidY - 1.5f * m + 6 * m), -90, dir * 90, false);
				area.LineTo (gx + dir * 6 * m, f.MidY + 1.5f * m);
				area.ArcTo (new SKRect (gx - 6 * m, f.MidY + 1.5f * m - 6 * m, gx + 6 * m, f.MidY + 1.5f * m + 6 * m), left ? 0 : 180, dir * 90, false);
				c.DrawPath (area, line);
				c.DrawRect (left ? gx - m : gx, f.MidY - 1.5f * m, m, 3 * m, line);
				c.DrawCircle (gx + dir * 6 * m, f.MidY, 2, spot);
				c.DrawCircle (gx + dir * 10 * m, f.MidY, 2, spot);
			}
		}

		/// <summary>Mancha suave de la categoría y punto con borde blanco en la posición del evento.</summary>
		static void DrawEvent (SKCanvas c, SKPoint p, string color, float m)
		{
			var col = ParseColor (color);
			float r = 3.5f * m;
			using var shader = SKShader.CreateRadialGradient (p, r, new[] { col.WithAlpha (150), col.WithAlpha (0) }, null, SKShaderTileMode.Clamp);
			using var blob = new SKPaint { Shader = shader, IsAntialias = true };
			c.DrawCircle (p, r, blob);
			using var fill = new SKPaint { Color = col, IsAntialias = true };
			using var edge = new SKPaint { Color = SKColors.White, IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = 1.5f };
			c.DrawCircle (p, 0.25f * m, fill);
			c.DrawCircle (p, 0.25f * m, edge);
		}

		/// <summary>Leyenda en filas: círculo de color, nombre y número de eventos.</summary>
		static void DrawLegend (SKCanvas c, IEnumerable<MapLegend> legend, SKFont font)
		{
			float x = LEFT, y = TOP + FIELD_H + 42;
			using var ink = new SKPaint { Color = SKColors.White, IsAntialias = true };
			foreach (var item in legend ?? Enumerable.Empty<MapLegend> ()) {
				string label = item.Name + " (" + item.Count + ")";
				float w = 26 + font.MeasureText (label) + 34;
				if (x + w > LEFT + FIELD_W) {
					x = LEFT;
					y += 34;
				}
				using var dot = new SKPaint { Color = ParseColor (item.Color), IsAntialias = true };
				c.DrawCircle (x + 8, y - 8, 8, dot);
				c.DrawText (label, x + 26, y, SKTextAlign.Left, font, ink);
				x += w;
			}
		}

		static void DrawPill (SKCanvas c, SKRect f, string msg)
		{
			using var font = new SKFont (SKTypeface.Default, 26);
			float w = font.MeasureText (msg);
			using var pill = new SKPaint { Color = new SKColor (255, 255, 255, 200), IsAntialias = true };
			c.DrawRoundRect (f.MidX - w / 2 - 14, f.MidY - 30, w + 28, 46, 10, 10, pill);
			using var text = new SKPaint { Color = SKColor.Parse ("#475569"), IsAntialias = true };
			c.DrawText (msg, f.MidX, f.MidY + 4, SKTextAlign.Center, font, text);
		}

		static SKColor ParseColor (string hex) => SKColor.TryParse (hex ?? "", out var c) ? c : SKColor.Parse ("#E8A33D");
	}
}
