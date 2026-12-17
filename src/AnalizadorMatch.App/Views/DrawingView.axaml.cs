//
//  Copyright (C) 2026 AnalizadorMatch contributors
//
//  This program is free software; you can redistribute it and/or modify
//  it under the terms of the GNU General Public License as published by
//  the Free Software Foundation; either version 3 of the License, or
//  (at your option) any later version.
//
using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using AnalizadorMatch.App.ViewModels;

namespace AnalizadorMatch.App.Views
{
	public partial class DrawingView : UserControl
	{
		Point? start;

		public DrawingView () => InitializeComponent ();

		// Coordenadas 0–1 del fotograma dentro de la imagen (Stretch=Uniform deja márgenes)
		Point Normalize (Point p)
		{
			var size = (DataContext as DrawingViewModel)?.Preview?.Size ?? new Size (1, 1);
			var b = Pic.Bounds;
			double s = Math.Min (b.Width / size.Width, b.Height / size.Height);
			if (s <= 0)
				s = 1;
			double w = size.Width * s, h = size.Height * s;
			double ox = (b.Width - w) / 2, oy = (b.Height - h) / 2;
			return new Point (Math.Clamp ((p.X - ox) / w, 0, 1), Math.Clamp ((p.Y - oy) / h, 0, 1));
		}

		void OnPressed (object sender, PointerPressedEventArgs e)
		{
			if (DataContext is not DrawingViewModel vm || vm.Preview == null)
				return;
			start = Normalize (e.GetPosition (Pic));
			e.Pointer.Capture (Pad);
		}

		void OnReleased (object sender, PointerReleasedEventArgs e)
		{
			if (start is not Point a || DataContext is not DrawingViewModel vm)
				return;
			var b = Normalize (e.GetPosition (Pic));
			start = null;
			e.Pointer.Capture (null);
			vm.Add (a.X, a.Y, b.X, b.Y);
		}

		void OnSavedSelected (object sender, SelectionChangedEventArgs e)
		{
			if (DataContext is DrawingViewModel vm && SavedList.SelectedItem is SavedDrawing item)
				vm.LoadCommand.Execute (item);
		}

		async void OnExportPng (object sender, RoutedEventArgs e)
		{
			if (DataContext is not DrawingViewModel vm || TopLevel.GetTopLevel (this) is not TopLevel top)
				return;
			var file = await top.StorageProvider.SaveFilePickerAsync (new FilePickerSaveOptions {
				Title = "Exportar fotograma dibujado", SuggestedFileName = "dibujo.png", DefaultExtension = "png",
				FileTypeChoices = new[] { FilePickerFileTypes.ImagePng }
			});
			if (file == null)
				return;
			var png = vm.PngBytes ();
			if (png == null)
				return;
			await using var s = await file.OpenWriteAsync ();
			await s.WriteAsync (png);
		}
	}
}
