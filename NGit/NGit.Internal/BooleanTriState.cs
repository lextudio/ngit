/*
 * Copyright (C) 2021 Simeon Andreev <simeon.danailov.andreev@gmail.com> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal;

using Sharpen;

/// <summary>A boolean value that can also have an unset state.</summary>
public class BooleanTriState : Sharpen.Enum {
	/// <summary>Value equivalent to <c>true</c>.</summary>
	[Sharpen.JavaName("TRUE")] public static readonly BooleanTriState True = (BooleanTriState)new BooleanTriState().Init("TRUE", 0);

	/// <summary>Value equivalent to <c>false</c>.</summary>
	[Sharpen.JavaName("FALSE")] public static readonly BooleanTriState False = (BooleanTriState)new BooleanTriState().Init("FALSE", 1);

	/// <summary>Value is not set.</summary>
	[Sharpen.JavaName("UNSET")] public static readonly BooleanTriState Unset = (BooleanTriState)new BooleanTriState().Init("UNSET", 2);

	private static readonly BooleanTriState[] values_ = { True, False, Unset };

	public static BooleanTriState[] Values() {
		return (BooleanTriState[])values_.Clone();
	}

	public static BooleanTriState ValueOf(string name) {
		return (BooleanTriState)Sharpen.Enum.ValueOf(typeof(BooleanTriState), name);
	}
}
