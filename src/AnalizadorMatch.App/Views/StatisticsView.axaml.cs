//
//  Copyright (C) 2026 AnalizadorMatch contributors
//
//  This program is free software; you can redistribute it and/or modify
//  it under the terms of the GNU General Public License as published by
//  the Free Software Foundation; either version 3 of the License, or
//  (at your option) any later version.
//
using System;
using System.IO;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using AnalizadorMatch.App.ViewModels;

namespace AnalizadorMatch.App.Views
{
	public partial class StatisticsView : UserControl
	{
		public StatisticsView () => InitializeComponent ();

		async void OnExportExcel (object sender, RoutedEventArgs e)
		{
			if (DataContext is not StatisticsViewModel vm || TopLevel.GetTopLevel (this) is not TopLevel top)
				return;
			var file = await top.StorageProvider.SaveFilePickerAsync (new FilePickerSaveOptions {
				Title = "Exportar a Excel", SuggestedFileName = "estadisticas.xlsx", DefaultExtension = "xlsx",
				FileTypeChoices = new[] { new FilePickerFileType ("Libro de Excel") { Patterns = new[] { "*.xlsx" } } }
			});
			if (file == null)
				return;
			await using var s = await file.OpenWriteAsync ();
			vm.SaveExcel (s);
		}

		async void OnExportPdf (object sender, RoutedEventArgs e)
		{
			if (DataContext is not StatisticsViewModel vm || TopLevel.GetTopLevel (this) is not TopLevel top)
				return;
			var file = await top.StorageProvider.SaveFilePickerAsync (new FilePickerSaveOptions {
				Title = "Exportar informe PDF", SuggestedFileName = "informe.pdf", DefaultExtension = "pdf",
				FileTypeChoices = new[] { new FilePickerFileType ("PDF") { Patterns = new[] { "*.pdf" } } }
			});
			if (file == null)
				return;
			await using var s = await file.OpenWriteAsync ();
			vm.SavePdf (s);
		}

		async void OnExport (object sender, RoutedEventArgs e)
		{
			if (DataContext is not StatisticsViewModel vm || TopLevel.GetTopLevel (this) is not TopLevel top)
				return;
			var file = await top.StorageProvider.SaveFilePickerAsync (new FilePickerSaveOptions {
				Title = "Exportar estadísticas", SuggestedFileName = "estadisticas.csv", DefaultExtension = "csv",
				FileTypeChoices = new[] { new FilePickerFileType ("CSV") { Patterns = new[] { "*.csv" } } }
			});
			if (file == null)
				return;
			await using var s = await file.OpenWriteAsync ();
			// Con BOM para que Excel reconozca las tildes
			await using var w = new StreamWriter (s, new System.Text.UTF8Encoding (true));
			await w.WriteAsync (vm.ToCsv ());
		}

		/// <summary>Guarda el mapa del campo con su leyenda como PNG (al doble de resolución, para informes).</summary>
		async void OnExportMap (object sender, Avalonia.Interactivity.RoutedEventArgs e)
		{
			var top = Avalonia.Controls.TopLevel.GetTopLevel (this);
			var file = await top.StorageProvider.SaveFilePickerAsync (new Avalonia.Platform.Storage.FilePickerSaveOptions {
				Title = "Exportar mapa del campo", SuggestedFileName = "mapa-campo.png", DefaultExtension = "png",
				FileTypeChoices = new[] { Avalonia.Platform.Storage.FilePickerFileTypes.ImagePng }
			});
			var path = file?.TryGetLocalPath ();
			if (path != null)
				ExportMap (path);
		}

		public void ExportMap (string path)
		{
			// Se dibuja una copia grande a 96 ppp (escalar al renderizar desplazaba los puntos)
			var vm = DataContext as StatisticsViewModel;
			var pitch = new PitchControl { Width = 1120, Height = 580, Heat = vm?.HeatMode ?? true, Attack = "→", Points = vm?.HeatPoints };
			var legend = new Avalonia.Controls.WrapPanel { MaxWidth = 1120 };
			foreach (var l in vm?.HeatLegend ?? new System.Collections.Generic.List<LegendItem> ()) {
				var item = new Avalonia.Controls.StackPanel { Orientation = Avalonia.Layout.Orientation.Horizontal, Spacing = 6, Margin = new Avalonia.Thickness (0, 0, 20, 4) };
				item.Children.Add (new Avalonia.Controls.Shapes.Ellipse { Width = 16, Height = 16, Fill = l.Brush, VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center });
				item.Children.Add (new Avalonia.Controls.TextBlock { Text = l.Name + " (" + l.Count + ")", FontSize = 20, Foreground = Avalonia.Media.Brushes.White });
				legend.Children.Add (item);
			}
			var title = new Avalonia.Controls.TextBlock { Text = vm?.HeatText ?? "", FontSize = 18, Foreground = Avalonia.Media.Brushes.LightGray };
			var root = new Avalonia.Controls.Border {
				Background = new Avalonia.Media.SolidColorBrush (Avalonia.Media.Color.Parse ("#1E1E1E")), Padding = new Avalonia.Thickness (16),
				Child = new Avalonia.Controls.StackPanel { Spacing = 10, Children = { title, pitch, legend } }
			};
			root.Measure (new Avalonia.Size (1152, double.PositiveInfinity));
			root.Arrange (new Avalonia.Rect (root.DesiredSize));
			var size = new Avalonia.PixelSize ((int)Math.Ceiling (root.Bounds.Width), (int)Math.Ceiling (root.Bounds.Height));
			using var bmp = new Avalonia.Media.Imaging.RenderTargetBitmap (size, new Avalonia.Vector (96, 96));
			bmp.Render (root);
			bmp.Save (path);
		}
	}
}
