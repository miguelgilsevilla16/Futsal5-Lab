//
//  Copyright (C) 2026 Futsal5Lab contributors
//
//  This program is free software; you can redistribute it and/or modify
//  it under the terms of the GNU General Public License as published by
//  the Free Software Foundation; either version 3 of the License, or
//  (at your option) any later version.
//
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Futsal5Lab.App.ViewModels;

namespace Futsal5Lab.App.Views
{
	public partial class TeamsView : UserControl
	{
		public TeamsView () => InitializeComponent ();

		TeamEditorViewModel VM => DataContext as TeamEditorViewModel;

		/// <summary>Con la lista aplicada sin errores, el desplegable se cierra y se ven los jugadores.</summary>
		void OnApplyRoster (object sender, Avalonia.Interactivity.RoutedEventArgs e)
		{
			if (VM?.RosterText == null)
				this.FindControl<Button> ("PasteRosterButton")?.Flyout?.Hide ();
		}

		async Task<string> PickImage (string title)
		{
			var files = await TopLevel.GetTopLevel (this).StorageProvider.OpenFilePickerAsync (new FilePickerOpenOptions {
				Title = title, AllowMultiple = false,
				FileTypeFilter = new[] { FilePickerFileTypes.ImageAll, FilePickerFileTypes.All }
			});
			return files.FirstOrDefault ()?.TryGetLocalPath ();
		}

		async void OnShield (object sender, RoutedEventArgs e)
		{
			var path = await PickImage ("Escudo del equipo");
			if (path != null)
				VM?.SetShield (path);
		}

		async void OnPhoto (object sender, RoutedEventArgs e)
		{
			if ((sender as Control)?.DataContext is not PlayerRow row)
				return;
			var path = await PickImage ("Foto del jugador");
			if (path != null)
				VM?.SetPhoto (row, path);
		}
	}
}
