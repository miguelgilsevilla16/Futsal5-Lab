//
//  Copyright (C) 2026 Futsal5Lab contributors
//
//  This program is free software; you can redistribute it and/or modify
//  it under the terms of the GNU General Public License as published by
//  the Free Software Foundation; either version 3 of the License, or
//  (at your option) any later version.
//
using System.Linq;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Avalonia.Platform.Storage;
using Futsal5Lab.App.ViewModels;

namespace Futsal5Lab.App.Views
{
	public partial class HomeView : UserControl
	{
		public HomeView ()
		{
			AvaloniaXamlLoader.Load (this);
		}

		async void OnImport (object sender, RoutedEventArgs e)
		{
			if (DataContext is not MainWindowViewModel vm || vm.Projects == null)
				return;
			var files = await TopLevel.GetTopLevel (this).StorageProvider.OpenFilePickerAsync (new FilePickerOpenOptions {
				Title = "Importar partido", AllowMultiple = false,
				FileTypeFilter = new[] { new FilePickerFileType ("Partido (.f5l, .lgm)") { Patterns = new[] { "*.f5l", "*.lgm" } }, FilePickerFileTypes.All }
			});
			var path = files.FirstOrDefault ()?.TryGetLocalPath ();
			if (path == null)
				return;
			vm.Projects.ImportFrom (path);
			// El aviso del resultado está en Proyectos, con el partido importado seleccionado
			vm.Section = Section.Projects;
		}
	}
}
