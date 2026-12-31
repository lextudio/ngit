/*
 * Copyright (C) 2014, Arthur Daussy <arthur.daussy@obeo.fr> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Attributes;

using Sharpen;
using CoreConfig = NGit.CoreConfig;

/// <summary>
/// An interface used to retrieve the global and info
/// <see cref="AttributesNode"/>s.
/// </summary>
[Sharpen.JavaName("AttributesNodeProvider")]
public interface IAttributesNodeProvider {
	/// <summary>
	/// Retrieve the <see cref="AttributesNode"/> that
	/// holds the information located in $GIT_DIR/info/attributes file.
	/// </summary>
	/// <value>
	/// the <see cref="AttributesNode"/> that holds
	///         the information located in $GIT_DIR/info/attributes file.
	/// </value>
	/// <exception cref="System.IO.IOException">if an error is raised while parsing the attributes file</exception>
	AttributesNode InfoAttributesNode { get; }

	/// <summary>
	/// Retrieve the <see cref="AttributesNode"/> that
	/// holds the information located in the global gitattributes file.
	/// </summary>
	/// <value>
	/// the <see cref="AttributesNode"/> that holds
	///         the information located in the global gitattributes file.
	/// </value>
	/// <exception cref="System.IO.IOException">
	/// java.io.IOException if an error is raised while parsing the
	///             attributes file
	/// </exception>
	/// <seealso cref="CoreConfig.AttributesFile"/>
	AttributesNode GlobalAttributesNode { get; }
}
