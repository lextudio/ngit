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

/*
 * A boolean value that can also have an unset state.
 */
public class BooleanTriState : Sharpen.Enum {
	/*
	 * Value equivalent to {@code true}.
	 */
	public static readonly BooleanTriState TRUE = (BooleanTriState)new BooleanTriState().Init("TRUE", 0);

	/*
	 * Value equivalent to {@code false}.
	 */
	public static readonly BooleanTriState FALSE = (BooleanTriState)new BooleanTriState().Init("FALSE", 1);

	/*
	 * Value is not set.
	 */
	public static readonly BooleanTriState UNSET = (BooleanTriState)new BooleanTriState().Init("UNSET", 2);

	private static readonly BooleanTriState[] values_ = { TRUE, FALSE, UNSET };

	public static BooleanTriState[] Values() {
		return (BooleanTriState[])values_.Clone();
	}

	public static BooleanTriState ValueOf(string name) {
		return (BooleanTriState)Sharpen.Enum.ValueOf(typeof(BooleanTriState), name);
	}
}
