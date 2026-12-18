//
//  Copyright (C) 2026 AnalizadorMatch contributors
//
//  This program is free software; you can redistribute it and/or modify
//  it under the terms of the GNU General Public License as published by
//  the Free Software Foundation; either version 3 of the License, or
//  (at your option) any later version.
//
using System;
using System.Collections.Generic;

namespace AnalizadorMatch.Core.Store
{
	/// <summary>
	/// Marcador físico del vídeo (zona del reloj) o partido sin crono.
	/// Las zonas son fracciones (0–1) del fotograma, independientes de la resolución.
	/// </summary>
	public class ScoreboardInfo
	{
		/// <summary>Null en proyectos anteriores. Una entrada por parte que alcanza 1:00.</summary>
		public List<LastMinuteTrack> LastMinutes { get; set; }

		/// <summary>true: el partido se juega sin crono (tiempo corrido o paradas manuales).</summary>
		public bool NoClock { get; set; }
		/// <summary>La zona la dibujó el usuario (no la detectó el programa).</summary>
		public bool Manual { get; set; }

		/// <summary>Instante del vídeo (ms) en que el reloj empieza a correr por primera vez: inicio de la 1ª parte detectado.</summary>
		public int? StartMs { get; set; }

		/// <summary>Inicio de cada parte detectado en el vídeo (ms); la primera coincide con StartMs.</summary>
		public System.Collections.Generic.List<int> PeriodStarts { get; set; }

		/// <summary>
		/// Instantes del vídeo (ms) en que cambió cada segundo del reloj, medidos a 10 Hz. Si existen, el reloj de la app cuenta
		/// estos cambios reales (no un cálculo con paradas), así que no se descuadra en todo el partido.
		/// </summary>
		public System.Collections.Generic.List<int> Ticks { get; set; }

		/// <summary>Zona que cambia cada segundo (dígitos de segundos); se usa para saber si el reloj corre.</summary>
		public double PulseX { get; set; }
		public double PulseY { get; set; }
		public double PulseW { get; set; }
		public double PulseH { get; set; }

		/// <summary>Miniatura PNG del recorte del reloj, para comprobar en la zona Marcador que es el correcto. Null si no se capturó.</summary>
		public byte[] CropPng { get; set; }

		/// <summary>Zona completa del reloj, para mostrarla.</summary>
		public double X { get; set; }
		public double Y { get; set; }
		public double W { get; set; }
		public double H { get; set; }
	}

	public class ClockRun
	{
		public int StartMs { get; set; }
		public int EndMs { get; set; }
	}

	/// <summary>Intervalos de vídeo [StartMs, EndMs). Una lista vacía indica que no se pudo validar SS.d.</summary>
	public class LastMinuteTrack
	{
		public int PeriodStartMs { get; set; }
		public int MinuteMs { get; set; }
		public List<ClockRun> Runs { get; set; } = new List<ClockRun> ();
		/// <summary>Si el clip comienza con la parte en curso, segundos que faltan al comienzo del clip.</summary>
		public int? ClipInitialSeconds { get; set; }
		public int Anchors { get; set; }

		/// <summary>Consulta independiente de la posición anterior. Rechaza datos truncados o solapados.</summary>
		public int? RemainingMs (int atMs)
		{
			if (atMs < MinuteMs || MinuteMs < PeriodStartMs || PeriodStartMs < 0 || Runs == null)
				return null;
			int previous = MinuteMs, used = 0, total = 0;
			foreach (var r in Runs) {
				if (r == null || r.StartMs < previous || r.EndMs <= r.StartMs)
					return null;
				int length = r.EndMs - r.StartMs;
				if (length > 60000 - total)
					return null;
				total += length;
				used += Math.Clamp (atMs - r.StartMs, 0, length);
				previous = r.EndMs;
			}
			return total == 60000 ? 60000 - used : null;
		}
	}
}
