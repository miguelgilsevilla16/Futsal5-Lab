//
//  Copyright (C) 2026 Futsal5Lab contributors
//
//  This program is free software; you can redistribute it and/or modify
//  it under the terms of the GNU General Public License as published by
//  the Free Software Foundation; either version 3 of the License, or
//  (at your option) any later version.
//
using System;
using System.IO;
using System.Linq;
using Avalonia.Headless;
using Avalonia.Headless.NUnit;
using Avalonia.Controls;
using Futsal5Lab.App;
using Futsal5Lab.App.ViewModels;
using Futsal5Lab.App.Templates;
using Futsal5Lab.Core.Store;
using NUnit.Framework;

namespace Futsal5Lab.App.Tests
{
	public class TestTemplateEditors
	{
		string dir;

		[SetUp]
		public void SetUp () => dir = Path.Combine (Path.GetTempPath (), "am-te-" + Guid.NewGuid ().ToString ("N"));

		[TearDown]
		public void TearDown () { if (Directory.Exists (dir)) Directory.Delete (dir, true); }

		[AvaloniaTest]
		public void DashboardEditorDuplicatesEditsAndSaves ()
		{
			var ed = new DashboardEditorViewModel (new AppServices (dir));
			ed.SelectedName = FutsalTemplate.NAME;
			Assert.That (ed.IsStatic, "system template is read-only");
			Assert.That (ed.SaveCommand.CanExecute (null), Is.False);
			Assert.That (ed.Rows.Count, Is.EqualTo (FutsalTemplate.Create ().List.Count), "sin fila vacía en la de sistema");

			ed.DuplicateCommand.Execute (null);
			string copy = ed.SelectedName;
			Assert.That (copy, Is.Not.EqualTo (FutsalTemplate.NAME));
			Assert.That (ed.IsStatic, Is.False);
			ed.Rows [0].Before = 7;
			ed.Rows [0].Name = "Salida editada";
			ed.RemoveRowCommand.Execute (ed.Rows [1]);
			var nr = ed.Rows.Last ();
			Assert.That (nr.IsNew, "fila vacía al final");
			nr.Name = "Presión tras pérdida";
			Assert.That (nr.IsNew, Is.False);
			Assert.That (ed.Rows.Last ().IsNew, "aparece otra fila vacía");
			nr.Color = "#AA3355";
			nr.Key = "s"; // repetida con Salida de presión
			ed.SaveCommand.Execute (null);
			Assert.That (ed.Message, Does.Contain ("ya la usa «Salida editada»"));
			nr.Key = "⇧9";
			nr.SetFieldCommand.Execute ("1");
			ed.SaveCommand.Execute (null);
			Assert.That (ed.Message, Is.EqualTo ("Guardado."));

			// Al recargar desde disco se conserva, y la de sistema sigue intacta
			var s2 = new AppServices (dir);
			var d = s2.Dashboards.Load (copy);
			var bs = d.List.OfType<AnalysisEventButton> ().ToList ();
			Assert.That (bs.Count, Is.EqualTo (FutsalTemplate.Create ().List.Count));
			Assert.That (bs.Any (b => b.EventType.Name == "Salida editada" && b.Start.TotalSeconds == 7));
			var added = bs.Single (b => b.EventType.Name == "Presión tras pérdida");
			Assert.That (added.HotKey.Defined && added.HotKey.Modifier > 0);
			Assert.That (s2.Dashboards.Load (FutsalTemplate.NAME).List.OfType<AnalysisEventButton> ().First ().EventType.Name, Is.EqualTo ("Salida de presión"));

			// Una segunda copia no pisa a la primera
			ed.SelectedName = FutsalTemplate.NAME;
			ed.DuplicateCommand.Execute (null);
			Assert.That (new AppServices (dir).Dashboards.TemplatesNames, Does.Contain (copy).And.Contain (ed.SelectedName));

			// Borrar pide confirmación
			ed.DeleteCommand.Execute (null);
			Assert.That (ed.ConfirmDelete);
			string del = ed.SelectedName;
			ed.DeleteCommand.Execute (null);
			Assert.That (ed.Names, Does.Not.Contain (del));
		}

		[AvaloniaTest]
		public void DashboardEditorAsksAboutTheFieldAndOffersPredefinedEvents ()
		{
			var services = new AppServices (dir);
			var vm = new MainWindowViewModel (new ProjectsViewModel (services, p => null), null);
			var ed = vm.Dashboards;
			ed.NewName = "Mi panel";
			ed.NewCommand.Execute (null);
			Assert.That (ed.Predefined, Does.Contain ("Tiro a puerta").And.Contain ("Parada de tiro a puerta"));
			ed.PredefinedPick = "Tiro a puerta";
			Assert.That (ed.Rows.Single (r => r.Name == "Tiro a puerta").UsesField, Is.True, "predefinido de campo");
			Assert.That (ed.Predefined, Does.Not.Contain ("Tiro a puerta"));
			Assert.That (ed.Rows [ed.Rows.Count - 2].Name, Is.EqualTo ("Tiro a puerta"), "el predefinido va antes de la fila vacía");
			var mine = ed.Rows.Last ();
			Assert.That (mine.FieldPending && !mine.FieldPendingShown, "la fila vacía no pregunta «¿Campo?»");
			mine.Name = "Bloqueo";
			Assert.That (mine.FieldPendingShown);
			ed.SaveCommand.Execute (null);
			Assert.That (ed.Message, Does.Contain ("Bloqueo").And.Contain ("campo"));
			mine.SetFieldCommand.Execute ("0");
			ed.SaveCommand.Execute (null);
			Assert.That (ed.Message, Is.EqualTo ("Guardado."));
			var d = new AppServices (dir).Dashboards.Load ("Mi panel");
			var types = d.List.OfType<AnalysisEventButton> ().ToDictionary (b => b.EventType.Name, b => b.EventType.TagFieldPosition);
			Assert.That (types ["Tiro a puerta"], Is.True);
			Assert.That (types ["Bloqueo"], Is.False);
		}

		// Probado en Windows (22/12/2026): «Duplicar» no usaba el nombre escrito
		[AvaloniaTest]
		public void DuplicateUsesTheTypedName ()
		{
			var services = new AppServices (dir);
			var vm = new MainWindowViewModel (new ProjectsViewModel (services, p => null), null);
			var ed = vm.Teams;
			ed.SelectedName = ed.Names.First ();
			ed.NewName = "Mi copia";
			ed.DuplicateCommand.Execute (null);
			Assert.That (ed.SelectedName, Is.EqualTo ("Mi copia"));
			Assert.That (ed.NewName, Is.Empty);
			ed.SelectedName = ed.Names.First ();
			ed.NewName = "Mi copia";
			ed.DuplicateCommand.Execute (null);
			Assert.That (ed.Message, Does.Contain ("Ya existe"));
			ed.NewName = "";
			ed.DuplicateCommand.Execute (null);
			Assert.That (ed.SelectedName, Does.EndWith ("copia"), "sin nombre escrito, como antes");
		}

		[Test]
		public void RosterLinesAreParsed ()
		{
			var r = TeamEditorViewModel.ParseRoster ("1 Juan Pérez (P)\r\n4. Luis García López\n\n7 - Mario\n13\tÁlex Ruiz portero", out string error);
			Assert.That (error, Is.Null);
			Assert.That (r.Select (x => (x.Number, x.Name, x.LastName, x.Keeper)), Is.EqualTo (new [] {
				(1, "Juan", "Pérez", true), (4, "Luis", "García López", false), (7, "Mario", "", false), (13, "Álex", "Ruiz", true) }));
			TeamEditorViewModel.ParseRoster ("Juan Pérez", out error);
			Assert.That (error, Does.Contain ("Línea 1").And.Contain ("dorsal"));
			TeamEditorViewModel.ParseRoster ("3 Ana\n3 Eva", out error);
			Assert.That (error, Does.Contain ("repetido"));
		}

		// Primera versión (22/12/2026): los equipos traían «Jugador 1…20» y había que renombrarlos uno a uno
		[AvaloniaTest]
		public void PastedRosterReplacesPlayersAndKeepsPhotos ()
		{
			var services = new AppServices (dir);
			var vm = new MainWindowViewModel (new ProjectsViewModel (services, p => null), null);
			var ed = vm.Teams;
			ed.NewName = "Plantilla pegada";
			ed.NewCommand.Execute (null);
			ed.Rows [0].Name = "Luis";
			ed.Rows [0].Number = 4;
			var photo = new Futsal5Lab.Core.Common.Image (new SkiaSharp.SKBitmap (8, 8));
			ed.Rows [0].PhotoImage = photo;
			ed.RosterText = "1 Juan Pérez (P)\n4 Luis García\n7 Mario Ruiz";
			ed.ApplyRosterCommand.Execute (null);
			Assert.That (ed.Message, Does.StartWith ("3 jugadores"));
			Assert.That (ed.Rows.Where (r => !r.IsNew).Select (r => r.Number + " " + r.Name), Is.EqualTo (new [] { "1 Juan", "4 Luis", "7 Mario" }));
			Assert.That (ed.Rows.Last ().IsNew, "sigue la fila vacía al final");
			Assert.That (ed.Rows [0].IsGoalkeeper, Is.True);
			Assert.That (ed.Rows [1].PhotoImage, Is.SameAs (photo), "la foto del dorsal 4 se conserva");
			ed.SaveCommand.Execute (null);
			var t = new AppServices (dir).Teams.Load ("Plantilla pegada");
			Assert.That (t.List.Select (p => p.Name + " " + p.LastName), Is.EquivalentTo (new [] { "Juan Pérez", "Luis García", "Mario Ruiz" }));
			Assert.That (t.List.Single (p => p.Number == 1).Position, Is.EqualTo ("Portero"));
		}

		[AvaloniaTest]
		public void TeamEditorCreatesAndSavesPlayers ()
		{
			var services = new AppServices (dir);
			var projects = new ProjectsViewModel (services, p => null);
			var vm = new MainWindowViewModel (projects, null);
			var ed = vm.Teams;
			ed.NewName = "Mi equipo";
			ed.NewCommand.Execute (null);
			Assert.That (ed.SelectedName, Is.EqualTo ("Mi equipo"));
			Assert.That (projects.TeamNames, Does.Contain ("Mi equipo"), "project form sees the new template");
			ed.TeamName = "CD Futsal";
			// Solo hay la fila vacía; al escribir el nombre aparece otra debajo, sin dorsal propuesto
			Assert.That (ed.Rows.Count, Is.EqualTo (1));
			Assert.That (ed.Rows [0].IsNew && ed.Rows [0].Number == null);
			ed.Rows [0].Name = "Ana"; ed.Rows [0].Number = 10; ed.Rows [0].Position = "Pívot";
			Assert.That (ed.Rows.Count, Is.EqualTo (2));
			Assert.That (ed.Rows [1].IsNew && ed.Rows [1].Number == null);
			ed.Rows [1].Name = "Eva";
			ed.SaveCommand.Execute (null);
			Assert.That (ed.Message, Does.Contain ("Falta el dorsal de «Eva»"));
			ed.Rows [1].Number = 10;
			ed.SaveCommand.Execute (null);
			Assert.That (ed.Message, Does.Contain ("repetido"));
			ed.Rows [1].Number = 1;
			ed.SaveCommand.Execute (null);
			Assert.That (ed.Message, Is.EqualTo ("Guardado."));
			var t = new AppServices (dir).Teams.Load ("Mi equipo");
			Assert.That (t.TeamName, Is.EqualTo ("CD Futsal"));
			Assert.That (t.List.Select (p => p.Number + p.Name), Is.EquivalentTo (new[] { "10Ana", "1Eva" }));
			Assert.That (t.List.Single (p => p.Number == 10).Position, Is.EqualTo ("Pívot"));

			// Foto y escudo: se reducen a 256 px y se guardan con la plantilla
			string png = Path.Combine (dir, "foto.png");
			using (var bmp = new SkiaSharp.SKBitmap (800, 600)) {
				using (var c = new SkiaSharp.SKCanvas (bmp))
					c.Clear (SkiaSharp.SKColors.OrangeRed);
				using var data = SkiaSharp.SKImage.FromBitmap (bmp).Encode (SkiaSharp.SKEncodedImageFormat.Png, 90);
				File.WriteAllBytes (png, data.ToArray ());
			}
			ed.SetShield (png);
			ed.SetPhoto (ed.Rows [0], png);
			Assert.That (ed.Shield, Is.Not.Null);
			ed.SetPhoto (ed.Rows [1], Path.Combine (dir, "no-existe.png"));
			Assert.That (ed.Message, Does.StartWith ("No se pudo abrir la imagen"));
			ed.SaveCommand.Execute (null);
			t = new AppServices (dir).Teams.Load ("Mi equipo");
			Assert.That (t.Shield.Width, Is.EqualTo (256));
			Assert.That (t.List.Single (p => p.Name == "Ana").Photo.Height, Is.EqualTo (192));
			Assert.That (t.List.Single (p => p.Name == "Eva").Photo, Is.Null);
			ed.ClearShieldCommand.Execute (null);
			Assert.That (ed.Shield, Is.Null);
			ed.SelectedName = "Mi equipo";

			// Capturas de las dos pantallas
			string shots = Environment.GetEnvironmentVariable ("AM_SCREENSHOT_DIR");
			if (string.IsNullOrEmpty (shots))
				return;
			vm.Dashboards.SelectedName = FutsalTemplate.NAME;
			var w = new Futsal5Lab.App.Views.MainWindow { DataContext = vm, Width = 1366, Height = 768 };
			w.Show ();
			foreach (var (sec, file) in new[] { (Section.Dashboards, "paneles.png"), (Section.Teams, "equipos.png") }) {
				vm.ShowSectionCommand.Execute (sec);
				Avalonia.Threading.Dispatcher.UIThread.RunJobs ();
				w.CaptureRenderedFrame ().Save (Path.Combine (shots, file));
			}
		}
	
		[AvaloniaTest]
		public void ChangesAreSavedWhenLeavingATemplateOrTheSection ()
		{
			var services = new AppServices (dir);
			var vm = new MainWindowViewModel (new ProjectsViewModel (services, p => null), null);
			var ed = vm.Teams;
			ed.NewName = "Uno"; ed.NewCommand.Execute (null);
			ed.NewName = "Dos"; ed.NewCommand.Execute (null);
			ed.SelectedName = "Uno";
			Assert.That (ed.HasChanges, Is.False, "abrir no cuenta como cambio");
			ed.Rows [0].Name = "Ana"; ed.Rows [0].Number = 10;
			ed.SelectedName = "Dos";
			Assert.That (new AppServices (dir).Teams.Load ("Uno").List.Select (p => p.Name), Is.EqualTo (new [] { "Ana" }), "se guarda al cambiar de plantilla");

			// Con un error no se pierde: se vuelve a la plantilla y se avisa
			ed.Rows [0].Name = "Eva";
			ed.SelectedName = "Uno";
			Avalonia.Threading.Dispatcher.UIThread.RunJobs ();
			Assert.That (ed.SelectedName, Is.EqualTo ("Dos"));
			Assert.That (ed.Rows [0].Name, Is.EqualTo ("Eva"));
			Assert.That (ed.Message, Does.Contain ("Falta el dorsal"));
			// Cerrar la app con ese error: se avisa una vez y el segundo intento cierra
			vm.Section = Section.Projects;
			Assert.That (vm.HoldCloseForPendingTemplates (), Is.True);
			Assert.That (vm.Section, Is.EqualTo (Section.Teams));
			Assert.That (ed.Message, Does.Contain ("vuelva a cerrar"));
			Assert.That (vm.HoldCloseForPendingTemplates (), Is.False);

			// Al salir de la sección también se guarda
			ed.Rows [0].Number = 3;
			vm.Section = Section.Teams;
			vm.Section = Section.Projects;
			Assert.That (new AppServices (dir).Teams.Load ("Dos").List.Single ().Number, Is.EqualTo (3));
		}
	
		[AvaloniaTest]
		public void NewProjectDefaultsToOwnTeamAgainstTheGenericVisitor ()
		{
			var services = new AppServices (dir);
			var vm = new MainWindowViewModel (new ProjectsViewModel (services, p => null), null);
			vm.Teams.NewName = "Auditoría";
			vm.Teams.NewCommand.Execute (null);
			var form = new ProjectsViewModel (new AppServices (dir), p => null);
			Assert.That (form.HomeTeam, Is.EqualTo ("Auditoría"));
			Assert.That (form.AwayTeam, Is.EqualTo ("Equipo visitante"));
		}
	
		[AvaloniaTest]
		public void NewTemplateIsCreatedFromAButtonThatAsksTheName ()
		{
			var ed = new DashboardEditorViewModel (new AppServices (dir));
			var view = new Futsal5Lab.App.Views.DashboardsView { DataContext = ed };
			var w = new Avalonia.Controls.Window { Content = view, Width = 1200, Height = 700 };
			w.Show ();
			var actions = Avalonia.LogicalTree.LogicalExtensions.GetLogicalDescendants (view).OfType<Futsal5Lab.App.Views.TemplateActions> ().Single ();
			var newButton = actions.FindControl<Avalonia.Controls.Button> ("NewTemplateButton");
			Assert.That (Avalonia.LogicalTree.LogicalExtensions.GetLogicalDescendants (view).OfType<Avalonia.Controls.TextBox> ()
				.Any (t => t.Watermark?.ToString () == "Nombre de la nueva plantilla"), Is.False, "ya no hay campo de nombre fijo abajo");

			// Nueva…: se abre la ventanita, se escribe el nombre e Intro crea la plantilla
			newButton.Flyout.ShowAt (newButton);
			Avalonia.Threading.Dispatcher.UIThread.RunJobs ();
			var box = actions.FindControl<Avalonia.Controls.TextBox> ("NewNameBox");
			Assert.That (box.IsVisible && box.IsEffectivelyVisible, Is.True);
			box.Text = "Mi panel nuevo";
			box.RaiseEvent (new Avalonia.Input.KeyEventArgs { RoutedEvent = Avalonia.Input.InputElement.KeyDownEvent, Key = Avalonia.Input.Key.Enter });
			Assert.That (ed.Names, Does.Contain ("Mi panel nuevo"));
			Assert.That (ed.SelectedName, Is.EqualTo ("Mi panel nuevo"));

			// Duplicar…: propone «X copia» y duplica con el nombre escrito
			Assert.That (ed.SuggestedCopyName, Is.EqualTo ("Mi panel nuevo copia"));
			var dup = actions.FindControl<Avalonia.Controls.Button> ("DuplicateTemplateButton");
			dup.Flyout.ShowAt (dup);
			Avalonia.Threading.Dispatcher.UIThread.RunJobs ();
			Assert.That (ed.NewName, Is.EqualTo ("Mi panel nuevo copia"));
			actions.FindControl<Avalonia.Controls.Button> ("ConfirmDuplicateButton").RaiseEvent (new Avalonia.Interactivity.RoutedEventArgs (Avalonia.Controls.Button.ClickEvent));
			Assert.That (ed.Names, Does.Contain ("Mi panel nuevo copia"));
			w.Close ();
		}
	}
}
