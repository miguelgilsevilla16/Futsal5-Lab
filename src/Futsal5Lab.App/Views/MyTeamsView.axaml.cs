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
using Avalonia.LogicalTree;
using Futsal5Lab.App.ViewModels;

namespace Futsal5Lab.App.Views
{
	public partial class MyTeamsView : UserControl
	{
		public MyTeamsView () => InitializeComponent ();

		MyTeamsViewModel VM => DataContext as MyTeamsViewModel;

		/// <summary>Intro en el nombre del equipo nuevo lo crea.</summary>
		void OnNewKey (object sender, KeyEventArgs e)
		{
			if (e.Key == Key.Enter && VM?.CreateCommand.CanExecute (null) == true) {
				VM.CreateCommand.Execute (null);
				e.Handled = true;
			}
		}

		void OnRename (object sender, RoutedEventArgs e)
		{
			var button = (Control)sender;
			if (button.DataContext is not TeamCard card || VM == null)
				return;
			var box = ((Control)button.Parent).GetLogicalChildren ().OfType<TextBox> ().FirstOrDefault ();
			string err = VM.Rename (card, box?.Text);
			VM.Message = err;
		}
	}
}
