//
//  Copyright (C) 2026 Futsal5Lab contributors
//
//  This program is free software; you can redistribute it and/or modify
//  it under the terms of the GNU General Public License as published by
//  the Free Software Foundation; either version 3 of the License, or
//  (at your option) any later version.
//
using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using Futsal5Lab.App.Drawing;
using Futsal5Lab.Core.Common;
using Futsal5Lab.Core.Store;
using SkiaSharp;

namespace Futsal5Lab.App.ViewModels
{
	/// <summary>
	/// Al reproducir y pasar por el instante de un dibujo guardado, el vídeo se detiene y se ve el fotograma con el dibujo
	/// durante SHOW_MS; después sigue. Espacio lo quita antes. Va en el sitio del vídeo (la ventana nativa no admite nada encima).
	/// </summary>
	public partial class SketchPlaybackViewModel : ObservableObject
	{
		public const int SHOW_MS = 3000;
		/// <summary>Salto máximo entre dos lecturas para considerarlo reproducción y no una búsqueda.</summary>
		const int MAX_STEP_MS = 1500;

		readonly Project project;
		readonly PlayerViewModel player;
		readonly Func<int, SKBitmap> frameAt;
		readonly Func<bool> enabled;
		double last;
		int shown; // cambia con cada dibujo: lo que llegue tarde de uno anterior se descarta

		[ObservableProperty] Bitmap image;

		/// <summary>Espera antes de seguir; las pruebas la acortan.</summary>
		public Func<Task> Wait { get; set; } = () => Task.Delay (SHOW_MS);

		public SketchPlaybackViewModel (Project project, PlayerViewModel player, Func<int, SKBitmap> frameAt, Func<bool> enabled)
		{
			this.project = project;
			this.player = player;
			this.frameAt = frameAt;
			this.enabled = enabled;
			last = player.Position;
			player.PropertyChanged += OnPlayer;
			player.HoldEnded += Hide;
		}

		public void Detach ()
		{
			player.PropertyChanged -= OnPlayer;
			player.HoldEnded -= Hide;
			Hide ();
		}

		void Hide ()
		{
			shown++;
			Image = null;
		}

		void OnPlayer (object sender, System.ComponentModel.PropertyChangedEventArgs e)
		{
			if (e.PropertyName != nameof (PlayerViewModel.Position))
				return;
			double from = last, to = player.Position;
			last = to;
			if (!enabled () || player.Holding || !player.IsPlaying || to <= from || to - from > MAX_STEP_MS)
				return;
			var sketch = project.FrameSketches?.FirstOrDefault (s => s.TimeMs > from && s.TimeMs <= to && s.Shapes?.Count > 0);
			if (sketch != null)
				Current = Show (sketch);
		}

		/// <summary>Dibujo en marcha (para las pruebas).</summary>
		public Task Current { get; private set; } = Task.CompletedTask;

		async Task Show (FrameSketch sketch)
		{
			player.Hold ();
			int id = ++shown;
			try {
				byte [] png = await Task.Run (() => {
					using var frame = frameAt (sketch.TimeMs);
					if (frame == null)
						return null;
					using var drawn = FrameDrawingRenderer.Render (frame, sketch.Shapes);
					return FrameDrawingRenderer.ToPng (drawn);
				});
				if (id != shown)
					return;
				if (png != null) {
					Image = new Bitmap (new MemoryStream (png));
					await Wait ();
				}
			} catch (Exception ex) {
				Log.Exception (ex);
			}
			if (id == shown)
				player.EndHold (true);
		}
	}
}
