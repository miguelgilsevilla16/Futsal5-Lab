//
//  Copyright (C) 2026 AnalizadorMatch contributors
//
//  This program is free software; you can redistribute it and/or modify
//  it under the terms of the GNU General Public License as published by
//  the Free Software Foundation; either version 3 of the License, or
//  (at your option) any later version.
//
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using AnalizadorMatch.App.ViewModels;

namespace AnalizadorMatch.App.Views
{
	public partial class SeasonView : UserControl
	{
		public SeasonView () => InitializeComponent ();

		async void OnExportExcel (object sender, RoutedEventArgs e)
		{
			if (DataContext is not SeasonViewModel vm || TopLevel.GetTopLevel (this) is not TopLevel top)
				return;
			var file = await top.StorageProvider.SaveFilePickerAsync (new FilePickerSaveOptions {
				Title = "Exportar temporada a Excel", SuggestedFileName = "temporada.xlsx", DefaultExtension = "xlsx",
				FileTypeChoices = new[] { new FilePickerFileType ("Libro de Excel") { Patterns = new[] { "*.xlsx" } } }
			});
			if (file == null)
				return;
			await using var s = await file.OpenWriteAsync ();
			vm.SaveExcel (s);
		}
	}
}
