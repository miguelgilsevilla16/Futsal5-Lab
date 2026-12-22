//
//  Copyright (C) 2026 Futsal5Lab contributors
//
//  This program is free software; you can redistribute it and/or modify
//  it under the terms of the GNU General Public License as published by
//  the Free Software Foundation; either version 3 of the License, or
//  (at your option) any later version.
//
using System.Threading.Tasks;
using Futsal5Lab.App.ViewModels;
using NUnit.Framework;

// Sin espacio de nombres: se aplica a todas las pruebas del ensamblado.
[SetUpFixture]
public class TestsSetup
{
	// Las pruebas crean proyectos con un descubridor falso e inmediato: sin hilo aparte, para que «Crear» termine al momento.
	[OneTimeSetUp]
	public void RunDiscoveryInline ()
	{
		ProjectsViewModel.Background = f => Task.FromResult (f ());
		// Los vídeos de las pruebas son rutas ficticias: cuentan como presentes salvo en la prueba que lo comprueba
		ProjectsViewModel.VideoExists = path => true;
	}
}
