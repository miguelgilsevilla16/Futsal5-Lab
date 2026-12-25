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
using System.IO;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using Newtonsoft.Json;

namespace Futsal5Lab.App.ViewModels
{
	public class SearchResult
	{
		public string Title { get; set; }
		public string Detail { get; set; }
		public Action Go { get; set; }
	}

	/// <summary>Búsqueda global: secciones, acciones y eventos del proyecto (categoría, dorsal, jugador, parte).</summary>
	public partial class SearchViewModel : ObservableObject
	{
		readonly Func<IEnumerable<SearchResult>> source;

		public SearchViewModel (Func<IEnumerable<SearchResult>> source) => this.source = source;

		[ObservableProperty] bool isOpen;
		[ObservableProperty] string query = "";
		[ObservableProperty] List<SearchResult> results = new List<SearchResult> ();
		[ObservableProperty] int index;

		static string Norm (string s) => new string ((s ?? "").Normalize (System.Text.NormalizationForm.FormD)
			.Where (c => System.Globalization.CharUnicodeInfo.GetUnicodeCategory (c) != System.Globalization.UnicodeCategory.NonSpacingMark).ToArray ()).ToLowerInvariant ();

		partial void OnQueryChanged (string value) => Update ();

		public void Update ()
		{
			var words = Norm (Query).Split (' ', StringSplitOptions.RemoveEmptyEntries);
			Results = source ().Where (r => words.All (w => Norm (r.Title + " " + r.Detail).Contains (w))).Take (50).ToList ();
			Index = Results.Count > 0 ? 0 : -1;
		}

		public void Open ()
		{
			Query = "";
			Update ();
			IsOpen = true;
		}

		public void Pick ()
		{
			if (Index < 0 || Index >= Results.Count)
				return;
			var r = Results [Index];
			IsOpen = false;
			r.Go ();
		}
	}

	/// <summary>Preferencias del usuario (preferencias.json en la carpeta de datos).</summary>
	public partial class PreferencesViewModel : ObservableObject
	{
		[JsonIgnore] public string DataDir { get; private set; }
		string File => Path.Combine (DataDir, "preferencias.json");
		bool loading;

		[ObservableProperty] bool pauseOnTag;
		[ObservableProperty] bool followPlayhead = true;
		[ObservableProperty] double defaultZoom = 4;
		/// <summary>Abrir el campo grande para marcar la zona al etiquetar un evento.</summary>
		[ObservableProperty] bool askZone = true;
		/// <summary>Comprobar al abrir si hay una versión nueva publicada.</summary>
		[ObservableProperty] bool checkUpdates = true;
		/// <summary>Al reproducir, parar unos segundos en los dibujos guardados.</summary>
		[ObservableProperty] bool showSketches = true;
		/// <summary>Días entre copias de seguridad automáticas (0 = no).</summary>
		[ObservableProperty] int backupEveryDays = 7;
		/// <summary>Carpeta de las copias; vacía = la de por defecto.</summary>
		[ObservableProperty] string backupDir;

		public static PreferencesViewModel Load (string dataDir)
		{
			var p = new PreferencesViewModel { DataDir = dataDir, loading = true };
			try {
				if (System.IO.File.Exists (p.File))
					JsonConvert.PopulateObject (System.IO.File.ReadAllText (p.File), p);
			} catch (Exception) {
				// preferencias dañadas: se usan las de por defecto
			}
			p.loading = false;
			return p;
		}

		protected override void OnPropertyChanged (System.ComponentModel.PropertyChangedEventArgs e)
		{
			base.OnPropertyChanged (e);
			if (!loading && DataDir != null)
				System.IO.File.WriteAllText (File, JsonConvert.SerializeObject (new { PauseOnTag, FollowPlayhead, DefaultZoom, AskZone, CheckUpdates, ShowSketches, BackupEveryDays, BackupDir }, Formatting.Indented));
		}
	}
}
