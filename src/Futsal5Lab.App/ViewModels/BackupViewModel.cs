//
//  Copyright (C) 2026 Futsal5Lab contributors
//
//  This program is free software; you can redistribute it and/or modify
//  it under the terms of the GNU General Public License as published by
//  the Free Software Foundation; either version 3 of the License, or
//  (at your option) any later version.
//
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Futsal5Lab.App.Storage;

namespace Futsal5Lab.App.ViewModels
{
	/// <summary>Una copia de la lista, con su fecha legible.</summary>
	public record BackupItem (string Path, string Label)
	{
		public override string ToString () => Label;
	}

	/// <summary>Copias de seguridad en Preferencias: frecuencia, carpeta, copiar ahora y restaurar.</summary>
	public partial class BackupViewModel : ObservableObject
	{
		readonly PreferencesViewModel prefs;
		static readonly int [] days = { 0, 1, 7, 30 };

		public BackupViewModel (PreferencesViewModel prefs)
		{
			this.prefs = prefs;
			Refresh ();
		}

		public static string [] Frequencies { get; } = { "Desactivada", "Cada día", "Cada semana", "Cada mes" };

		public int Frequency {
			get => Math.Max (0, Array.IndexOf (days, prefs.BackupEveryDays));
			set {
				if (value >= 0)
					prefs.BackupEveryDays = days [value];
				OnPropertyChanged ();
			}
		}

		public string Dir => string.IsNullOrWhiteSpace (prefs.BackupDir) ? BackupService.DefaultDir (prefs.DataDir) : prefs.BackupDir;

		[ObservableProperty] List<BackupItem> items = new List<BackupItem> ();
		[ObservableProperty] BackupItem selected;
		[ObservableProperty] string status;
		/// <summary>Restaurar pide un segundo clic: sustituye los datos actuales.</summary>
		[ObservableProperty] bool confirming;
		public string RestoreLabel => Confirming ? "¿Seguro? Restaurar y reiniciar" : "Restaurar…";
		partial void OnConfirmingChanged (bool value) => OnPropertyChanged (nameof (RestoreLabel));
		partial void OnSelectedChanged (BackupItem value) => Confirming = false;

		/// <summary>Reinicia la app para restaurar con los datos sin cargar. Las pruebas la sustituyen.</summary>
		public Action Restart { get; set; } = () => {
			Process.Start (new ProcessStartInfo (Environment.ProcessPath, Program.WAIT_ARG + Environment.ProcessId) { UseShellExecute = false });
			Updater.Shutdown ();
		};

		void Refresh ()
		{
			try {
				Items = BackupService.List (Dir).Select (f => new BackupItem (f.FullName,
					f.LastWriteTime.ToString ("dd/MM/yyyy HH:mm") + " · " + Math.Max (1, f.Length / 1024) + " KB")).ToList ();
			} catch (Exception ex) {
				Items = new List<BackupItem> ();
				Status = "No se puede leer la carpeta de copias: " + ex.Message;
			}
			Selected = Items.FirstOrDefault ();
			OnPropertyChanged (nameof (Dir));
		}

		public void SetDir (string dir)
		{
			prefs.BackupDir = dir;
			Status = null;
			Refresh ();
		}

		[RelayCommand]
		void BackupNow ()
		{
			try {
				BackupService.Create (prefs.DataDir, Dir, DateTime.Now);
				Status = "Copia hecha.";
				Refresh ();
			} catch (Exception ex) {
				Status = "No se ha podido hacer la copia: " + ex.Message;
			}
		}

		[RelayCommand]
		void Restore ()
		{
			if (Selected == null)
				return;
			if (!Confirming) {
				Confirming = true;
				Status = "Los partidos, equipos y plantillas actuales se sustituyen por los de esa copia. Antes se guarda otra copia del estado actual.";
				return;
			}
			Confirming = false;
			if (!BackupService.IsValid (Selected.Path)) {
				Status = "Esa copia está dañada o ya no existe.";
				return;
			}
			BackupService.ScheduleRestore (prefs.DataDir, Selected.Path);
			Restart ();
		}
	}
}
