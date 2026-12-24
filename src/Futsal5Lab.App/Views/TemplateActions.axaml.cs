//
//  Copyright (C) 2026 Futsal5Lab contributors
//
//  This program is free software; you can redistribute it and/or modify
//  it under the terms of the GNU General Public License as published by
//  the Free Software Foundation; either version 3 of the License, or
//  (at your option) any later version.
//
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Futsal5Lab.App.ViewModels;

namespace Futsal5Lab.App.Views
{
	public partial class TemplateActions : UserControl
	{
		public TemplateActions () => InitializeComponent ();

		TemplateEditorViewModel VM => DataContext as TemplateEditorViewModel;

		void OnNewOpening (object sender, System.EventArgs e)
		{
			if (VM != null)
				VM.NewName = "";
			Focus ("NewNameBox");
		}

		void OnDuplicateOpening (object sender, System.EventArgs e)
		{
			if (VM != null)
				VM.NewName = VM.SuggestedCopyName;
			Focus ("CopyNameBox");
		}

		void Focus (string box)
		{
			Dispatcher.UIThread.Post (() => {
				var t = this.FindControl<TextBox> (box);
				t?.Focus ();
				t?.SelectAll ();
			}, DispatcherPriority.Input);
		}

		void OnConfirmNew (object sender, RoutedEventArgs e) => Confirm (true);

		void OnConfirmDuplicate (object sender, RoutedEventArgs e) => Confirm (false);

		/// <summary>Intro en el nombre equivale a pulsar el botón.</summary>
		void OnNameKey (object sender, KeyEventArgs e)
		{
			if (e.Key != Key.Enter)
				return;
			Confirm (((Control)sender).Name == "NewNameBox");
			e.Handled = true;
		}

		void Confirm (bool isNew)
		{
			var vm = VM;
			if (vm == null)
				return;
			var cmd = isNew ? vm.NewCommand : vm.DuplicateCommand;
			if (!cmd.CanExecute (null))
				return;
			cmd.Execute (null);
			// Hecho (el nombre queda vacío): se cierra; si no, sigue abierto con el aviso en la barra del editor
			if (string.IsNullOrEmpty (vm.NewName)) {
				this.FindControl<Button> (isNew ? "NewTemplateButton" : "DuplicateTemplateButton").Flyout?.Hide ();
			}
		}
	}
}
