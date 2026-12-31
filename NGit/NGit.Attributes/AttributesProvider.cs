/*
 * Copyright (C) 2015, Christian Halstrick <christian.halstrick@sap.com> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Attributes;

using Sharpen;

/// <summary>Interface for classes which provide git attributes</summary>
public interface AttributesProvider {
	/// <summary>Get attributes</summary>
	/// <value>the currently active attributes</value>
	global::NGit.Attributes.Attributes Attributes { get; }
}

public sealed class AttributesProviderLambda(System.Func<Attributes> body) : AttributesProvider {
	public Attributes Attributes => body();
}
