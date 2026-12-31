/*
 * Copyright (C) 2009, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Errors;

using Sharpen;

/// <summary>Indicates a text string is not a valid Git style configuration.</summary>
public class ConfigInvalidException : System.Exception {
	/// <summary>Construct an invalid configuration error.</summary>
	/// <param name="message">why the configuration is invalid.</param>
	public ConfigInvalidException(string message) : base(message) {
	}

	/// <summary>Construct an invalid configuration error.</summary>
	/// <param name="message">why the configuration is invalid.</param>
	/// <param name="cause">root cause of the error.</param>
	public ConfigInvalidException(string message, System.Exception cause) : base(message, cause) {
	}
}
