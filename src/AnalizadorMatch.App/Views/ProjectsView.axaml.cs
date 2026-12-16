//
//  Copyright (C) 2026 AnalizadorMatch contributors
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
using AnalizadorMatch.App.ViewModels;

namespace AnalizadorMatch.App.Views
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
	}
}
