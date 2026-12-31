/*
 * Copyright (C) 2010, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Transport;

using Sharpen;
using IRef = NGit.IRef;

/// <summary>Filters the list of refs that are advertised to the client.</summary>
/// <remarks>
/// <para>
/// The filter is called by <see cref="ReceivePack"/> and
/// <see cref="UploadPack"/> to ensure that the refs are
/// filtered before they are advertised to the client.
/// </para><para>
/// This can be used by applications to control visibility of certain refs based
/// on a custom set of rules.</para>
/// </remarks>
[Sharpen.JavaName("RefFilter")]
public interface IRefFilter {
	/// <summary>The default filter, allows all refs to be shown.</summary>
	[Sharpen.JavaName("DEFAULT")] public static readonly IRefFilter Default = new RefFilterLambda((refs) => refs);

	/// <summary>Filters a <c>Map</c> of refs before it is advertised to the client.</summary>
	/// <param name="refs">the refs which this method need to consider.</param>
	/// <returns>the filtered map of refs.</returns>
	Map<string, IRef> Filter(Map<string, IRef> refs);
}

public sealed class RefFilterLambda(System.Func<Map<string, IRef>, Map<string, IRef>> body) : IRefFilter {
	public Map<string, IRef> Filter(Map<string, IRef> a0) {
		return body(a0);
	}
}
