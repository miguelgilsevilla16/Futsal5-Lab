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
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using Avalonia.Media.Imaging;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using AnalizadorMatch.App.Drawing;
using AnalizadorMatch.Core.Store;
using SkiaSharp;

namespace AnalizadorMatch.App.ViewModels
{
	/// <summary>Un dibujo guardado en la lista lateral.</summary>
	public class SavedDrawing
	{
		public FrameSketch Drawing { get; set; }
		public string Label { get; set; }
	}

	/// <summary>
	/// Dibujo sobre un fotograma congelado del instante actual. El vídeo se reproduce en una ventana nativa que no admite
	/// superposiciones, así que se dibuja sobre una captura del fotograma y el dibujo se guarda en ese instante del partido.
	/// </summary>
	public partial class DrawingViewModel : ObservableObject
	{
		readonly Project project;
		readonly Func<int> position;
		readonly Func<int, SKBitmap> frameAt;
		readonly Action save;
		readonly List<SketchShape> shapes = new List<SketchShape> ();
		SKBitmap frame;
		int frameMs;

		public DrawingViewModel (Project project, Func<int> position, Func<int, SKBitmap> frameAt, Action save)
		{
			this.project = project;
			this.position = position;
			this.frameAt = frameAt;
			this.save = save;
		}

		[ObservableProperty] bool isOpen;
		[ObservableProperty] string tool = "arrow";
		[ObservableProperty] string text = "";
		[ObservableProperty] string message = "";
		[ObservableProperty] Bitmap preview;
		[ObservableProperty] ObservableCollection<SavedDrawing> saved = new ObservableCollection<SavedDrawing> ();

		public IReadOnlyList<SketchShape> Shapes => shapes;

		static string Stamp (int ms) => TimeSpan.FromMilliseconds (ms).ToString (@"h\:mm\:ss");

		[RelayCommand]
		void Open ()
		{
			int ms = position ();
			var f = frameAt (ms);
			if (f == null) {
				Message = "No se pudo leer el fotograma de este instante.";
				return;
			}
			frame?.Dispose ();
			frame = f;
			frameMs = ms;
			shapes.Clear ();
			Message = "";
			RefreshSaved ();
			IsOpen = true;
			Refresh ();
		}

		[RelayCommand]
		void SetTool (string id)
		{
			Tool = id;
			Message = id == "text" ? "Escribe el texto y haz clic donde debe ir." : "Arrastra para dibujar.";
		}

		/// <summary>Añade una forma con coordenadas 0–1. Texto: solo el punto inicial. Devuelve false si no se añade.</summary>
		public bool Add (double x1, double y1, double x2, double y2)
		{
			if (frame == null)
				return false;
			if (Tool == "text") {
				if (string.IsNullOrWhiteSpace (Text)) {
					Message = "Escribe el texto antes de colocarlo.";
					return false;
				}
				shapes.Add (new SketchShape { Kind = "text", X1 = x1, Y1 = y1, X2 = x1, Y2 = y1, Text = Text.Trim () });
			} else {
				if (Math.Abs (x2 - x1) + Math.Abs (y2 - y1) < 0.01)
					return false; // un clic suelto no dibuja nada
				shapes.Add (new SketchShape { Kind = Tool, X1 = x1, Y1 = y1, X2 = x2, Y2 = y2 });
			}
			Refresh ();
			return true;
		}

		[RelayCommand]
		void Undo ()
		{
			if (shapes.Count > 0) {
				shapes.RemoveAt (shapes.Count - 1);
				Refresh ();
			}
		}

		[RelayCommand]
		void Clear ()
		{
			shapes.Clear ();
			Refresh ();
		}

		[RelayCommand]
		void Save ()
		{
			if (frame == null)
				return;
			if (shapes.Count == 0) {
				Message = "No hay nada dibujado.";
				return;
			}
			project.FrameSketches ??= new List<FrameSketch> ();
			project.FrameSketches.Add (new FrameSketch { TimeMs = frameMs, Shapes = shapes.Select (s => s.Clone ()).ToList () });
			project.FrameSketches = project.FrameSketches.OrderBy (d => d.TimeMs).ToList ();
			save ();
			RefreshSaved ();
			Message = "Dibujo guardado en " + Stamp (frameMs) + ".";
		}

		[RelayCommand]
		void Load (SavedDrawing item)
		{
			if (item == null)
				return;
			var f = frameAt (item.Drawing.TimeMs);
			if (f == null) {
				Message = "No se pudo leer el fotograma de ese dibujo.";
				return;
			}
			frame?.Dispose ();
			frame = f;
			frameMs = item.Drawing.TimeMs;
			shapes.Clear ();
			shapes.AddRange (item.Drawing.Shapes.Select (s => s.Clone ()));
			Message = "Dibujo de " + Stamp (frameMs) + ".";
			Refresh ();
		}

		[RelayCommand]
		void Close ()
		{
			IsOpen = false;
			frame?.Dispose ();
			frame = null;
			shapes.Clear ();
			Preview = null;
		}

		/// <summary>PNG del fotograma con los dibujos actuales.</summary>
		public byte [] PngBytes ()
		{
			if (frame == null)
				return null;
			using var r = FrameDrawingRenderer.Render (frame, shapes);
			return FrameDrawingRenderer.ToPng (r);
		}

		void RefreshSaved ()
		{
			Saved = new ObservableCollection<SavedDrawing> ((project.FrameSketches ?? new List<FrameSketch> ())
				.Select (d => new SavedDrawing { Drawing = d, Label = Stamp (d.TimeMs) + " · " + d.Shapes.Count + " formas" }));
		}

		void Refresh ()
		{
			if (frame == null)
				return;
			using var r = FrameDrawingRenderer.Render (frame, shapes);
			var old = Preview;
			Preview = new Bitmap (new MemoryStream (FrameDrawingRenderer.ToPng (r)));
			// La imagen anterior puede seguir en pantalla hasta el siguiente ciclo de dibujo
			if (old != null)
				Dispatcher.UIThread.Post (() => old.Dispose (), DispatcherPriority.Background);
		}
	}
}
