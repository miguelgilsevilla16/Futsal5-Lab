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
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Futsal5Lab.App.ViewModels;

namespace Futsal5Lab.App.Views
{
	public partial class ProjectsView : UserControl
	{
		public ProjectsView ()
		{
			InitializeComponent ();
		}

		ProjectsViewModel VM => (ProjectsViewModel)DataContext;

		void OnDoubleTapped (object sender, TappedEventArgs e)
		{
			if (VM.OpenCommand.CanExecute (null))
				VM.OpenCommand.Execute (null);
		}

		async void OnBrowse (object sender, RoutedEventArgs e)
		{
			var files = await TopLevel.GetTopLevel (this).StorageProvider.OpenFilePickerAsync (new FilePickerOpenOptions {
				Title = "Elegir vídeo", AllowMultiple = false,
				FileTypeFilter = new[] { new FilePickerFileType ("Vídeo") { Patterns = new[] { "*.mp4", "*.mkv", "*.mov", "*.avi", "*.mts", "*.m2ts", "*.ts", "*.mpg", "*.wmv", "*.webm" } },
					FilePickerFileTypes.All }
			});
			var path = files.FirstOrDefault ()?.TryGetLocalPath ();
			if (path != null)
				VM.VideoPath = path;
		}
	
		async void OnExport (object sender, RoutedEventArgs e)
		{
			if (VM.Selected == null)
				return;
			var file = await TopLevel.GetTopLevel (this).StorageProvider.SaveFilePickerAsync (new FilePickerSaveOptions {
				Title = "Exportar partido", SuggestedFileName = VM.ExportFileName, DefaultExtension = "f5l",
				FileTypeChoices = new[] { new FilePickerFileType ("Partido de Futsal5 Lab") { Patterns = new[] { "*.f5l" } } }
			});
			var path = file?.TryGetLocalPath ();
			if (path != null)
				VM.ExportTo (path);
		}

		async void OnImport (object sender, RoutedEventArgs e)
		{
			var files = await TopLevel.GetTopLevel (this).StorageProvider.OpenFilePickerAsync (new FilePickerOpenOptions {
				Title = "Importar partido", AllowMultiple = false,
				FileTypeFilter = new[] { new FilePickerFileType ("Partido (.f5l, .lgm)") { Patterns = new[] { "*.f5l", "*.lgm" } }, FilePickerFileTypes.All }
			});
			var path = files.FirstOrDefault ()?.TryGetLocalPath ();
			if (path != null)
				VM.ImportFrom (path);
		}

		async void OnRelink (object sender, RoutedEventArgs e)
		{
			var files = await TopLevel.GetTopLevel (this).StorageProvider.OpenFilePickerAsync (new FilePickerOpenOptions {
				Title = "Buscar el vídeo del partido", AllowMultiple = false,
				FileTypeFilter = new[] { new FilePickerFileType ("Vídeo") { Patterns = new[] { "*.mp4", "*.mkv", "*.mov", "*.avi", "*.mts", "*.m2ts", "*.ts", "*.mpg", "*.wmv", "*.webm" } },
					FilePickerFileTypes.All }
			});
			var path = files.FirstOrDefault ()?.TryGetLocalPath ();
			if (path != null)
				VM.Relink (path);
		}
	}
}
