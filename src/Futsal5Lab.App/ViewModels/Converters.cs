//
//  Copyright (C) 2026 Futsal5Lab contributors
//
//  This program is free software; you can redistribute it and/or modify
//  it under the terms of the GNU General Public License as published by
//  the Free Software Foundation; either version 3 of the License, or
//  (at your option) any later version.
//
using Avalonia.Data.Converters;
using Avalonia.Media;

namespace Futsal5Lab.App.ViewModels
{
	public static class Converters
	{
		/// <summary>Fecha del partido en hora local: <c>MatchDate</c> se guarda en UTC y, sin convertir, sale un día antes en España.</summary>
		public static readonly IValueConverter LocalDate =
			new FuncValueConverter<System.DateTime, string> (d => d.ToLocalTime ().ToString ("dd/MM/yyyy"));

		public static readonly IValueConverter DeleteLabel =
			new FuncValueConverter<bool, string> (confirm => confirm ? "Confirmar eliminación" : "Eliminar");

		public static readonly IValueConverter PlayPauseIcon =
			new FuncValueConverter<bool, string> (playing => playing ? "/Assets/icons/pause.svg" : "/Assets/icons/play.svg");

		/// <summary>Texto en ámbar cuando hay que avisar (p. ej. no hay cinco en pista).</summary>
		public static readonly IValueConverter CautionBrush =
			new FuncValueConverter<bool, IBrush> (warn => warn ? new SolidColorBrush (Color.Parse ("#E8A33D")) : new SolidColorBrush (Color.Parse ("#999999")));

		public static readonly IValueConverter MuteIcon =
			new FuncValueConverter<bool, string> (muted => muted ? "/Assets/icons/volume-x.svg" : "/Assets/icons/volume-2.svg");

		/// <summary>Faltas: rojo a partir de la 5ª (siguiente falta = tiro libre sin barrera).</summary>
		public static readonly Avalonia.Data.Converters.IValueConverter WarningBrush = new Avalonia.Data.Converters.FuncValueConverter<bool, Avalonia.Media.IBrush> (
			w => w ? Avalonia.Media.Brushes.IndianRed : Avalonia.Media.Brushes.LightGray);

		/// <summary>Fila vacía del final de los editores: más tenue hasta que se rellena.</summary>
		public static readonly Avalonia.Data.Converters.IValueConverter BlankRowOpacity =
			new Avalonia.Data.Converters.FuncValueConverter<bool, double> (b => b ? 0.55 : 1.0);
	}
}
