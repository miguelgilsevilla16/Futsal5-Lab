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
	/// <summary>
	/// Mapa de calor sobre la pista de fútbol sala (40×20 m, igual que <c>PitchControl</c>), en PNG y en memoria.
	/// Cada punto (coordenadas normalizadas 0–1) suma una mancha radial; el color va de azul a rojo según la densidad.
	/// </summary>
	public static class HeatMapRenderer
	{
		public const int WIDTH = 800, HEIGHT = 400;
		public const string NO_DATA = "Sin datos de posición";

		static readonly SKColor FieldColor = SKColor.Parse ("#E7F3EA");
		static readonly SKColor LineColor = SKColor.Parse ("#64748B");

		// Azul (poca densidad) → verde → amarillo → rojo (mucha densidad)
		static readonly (float T, SKColor C)[] STOPS = {
			(0f, new SKColor (0, 80, 255)),
			(0.4f, new SKColor (0, 200, 80)),
			(0.7f, new SKColor (255, 220, 0)),
			(1f, new SKColor (230, 30, 30)),
		};

		/// <summary>PNG de la pista con el calor de los puntos. Sin puntos, la pista limpia con un aviso discreto.</summary>
		public static byte[] Render (IEnumerable<(double X, double Y)> points, string emptyText = NO_DATA)
		{
			var list = points?.ToList () ?? new List<(double X, double Y)> ();
			var info = new SKImageInfo (WIDTH, HEIGHT, SKColorType.Rgba8888, SKAlphaType.Premul);
			using var surface = SKSurface.Create (info);
			var canvas = surface.Canvas;
			canvas.Clear (FieldColor);
			DrawPitch (canvas);

			if (list.Count == 0) {
				using var typeface = SKTypeface.Default;
				using var font = new SKFont (typeface, 26);
				string msg = emptyText ?? NO_DATA;
				float w = font.MeasureText (msg);
				using var pill = new SKPaint { Color = new SKColor (255, 255, 255, 200), IsAntialias = true };
				canvas.DrawRoundRect (WIDTH / 2f - w / 2 - 14, HEIGHT / 2f - 30, w + 28, 46, 10, 10, pill);
				using var text = new SKPaint { Color = SKColor.Parse ("#475569"), IsAntialias = true };
				canvas.DrawText (msg, WIDTH / 2f, HEIGHT / 2f + 4, SKTextAlign.Center, font, text);
			} else {
				using var heat = Density (list);
				canvas.DrawBitmap (heat, 0, 0);
			}

			using var image = surface.Snapshot ();
			using var data = image.Encode (SKEncodedImageFormat.Png, 100);
			return data.ToArray ();
		}

		static void DrawPitch (SKCanvas canvas)
		{
			const float margin = 14;
			using var line = new SKPaint { Color = LineColor, IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = 3 };
			canvas.DrawRect (margin, margin, WIDTH - 2 * margin, HEIGHT - 2 * margin, line);
			canvas.DrawLine (WIDTH / 2f, margin, WIDTH / 2f, HEIGHT - margin, line);
			canvas.DrawCircle (WIDTH / 2f, HEIGHT / 2f, HEIGHT * 0.15f, line);
			// Porterías
			using var goal = new SKPaint { Color = LineColor, IsAntialias = true, Style = SKPaintStyle.Stroke, StrokeWidth = 5 };
			canvas.DrawLine (margin, HEIGHT / 2f - 30, margin, HEIGHT / 2f + 30, goal);
			canvas.DrawLine (WIDTH - margin, HEIGHT / 2f - 30, WIDTH - margin, HEIGHT / 2f + 30, goal);
		}

		/// <summary>Acumula una mancha radial por punto en un lienzo negro y luego lo traduce a color normalizado por el máximo.</summary>
		static SKBitmap Density (List<(double X, double Y)> points)
		{
			using var acc = new SKBitmap (WIDTH, HEIGHT, SKColorType.Rgba8888, SKAlphaType.Opaque);
			using (var canvas = new SKCanvas (acc)) {
				canvas.Clear (SKColors.Black);
				float radius = WIDTH * 0.07f;
				using var paint = new SKPaint { BlendMode = SKBlendMode.Plus, IsAntialias = true };
				foreach (var p in points) {
					var center = new SKPoint ((float)Math.Clamp (p.X, 0, 1) * WIDTH, (float)Math.Clamp (p.Y, 0, 1) * HEIGHT);
					using var shader = SKShader.CreateRadialGradient (center, radius,
						new[] { new SKColor (70, 70, 70), SKColors.Black }, null, SKShaderTileMode.Clamp);
					paint.Shader = shader;
					canvas.DrawCircle (center, radius, paint);
				}
			}

			int max = 1;
			for (int y = 0; y < HEIGHT; y++)
				for (int x = 0; x < WIDTH; x++)
					max = Math.Max (max, acc.GetPixel (x, y).Red);

			var heat = new SKBitmap (WIDTH, HEIGHT, SKColorType.Rgba8888, SKAlphaType.Unpremul);
			for (int y = 0; y < HEIGHT; y++)
				for (int x = 0; x < WIDTH; x++) {
					int red = acc.GetPixel (x, y).Red;
					if (red > 0)
						heat.SetPixel (x, y, Ramp (red / (float)max));
				}
			return heat;
		}

		/// <summary>Color del calor para v en 0–1, con transparencia creciente: lo poco denso queda casi transparente.</summary>
		public static SKColor Ramp (float v)
		{
			v = Math.Clamp (v, 0, 1);
			byte alpha = (byte)(60 + 170 * v);
			for (int i = 1; i < STOPS.Length; i++) {
				if (v <= STOPS [i].T) {
					var a = STOPS [i - 1];
					var b = STOPS [i];
					float k = (v - a.T) / (b.T - a.T);
					return new SKColor (
						(byte)(a.C.Red + (b.C.Red - a.C.Red) * k),
						(byte)(a.C.Green + (b.C.Green - a.C.Green) * k),
						(byte)(a.C.Blue + (b.C.Blue - a.C.Blue) * k), alpha);
				}
			}
			var last = STOPS [STOPS.Length - 1].C;
			return new SKColor (last.Red, last.Green, last.Blue, alpha);
		}
	}
}
