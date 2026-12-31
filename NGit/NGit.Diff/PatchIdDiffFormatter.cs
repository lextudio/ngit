/*
 * Copyright (C) 2011, Stefan Lay <stefan.lay@.com> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Diff;

using Sharpen;
using Constants = NGit.Constants;
using NullOutputStream = NGit.Util.Io.NullOutputStream;
using ObjectId = NGit.ObjectId;

/// <summary>A DiffFormatter used to calculate the patch-id of the diff.</summary>
public class PatchIdDiffFormatter : DiffFormatter {
	private readonly MessageDigest digest;

	/// <summary>Initialize a formatter to compute a patch id.</summary>
	public PatchIdDiffFormatter() : base(new DigestOutputStream(NullOutputStream.Instance, Constants.NewMessageDigest())) {
		digest = ((DigestOutputStream)OutputStream).GetMessageDigest();
	}

	/// <summary>Should be called after having called one of the format methods</summary>
	/// <value>the patch id calculated for the provided diff.</value>
	public virtual ObjectId CalulatedPatchId => ObjectId.FromRaw(digest.Digest());

	protected internal override void WriteHunkHeader(int aStartLine, int aEndLine, int bStartLine, int bEndLine, string funcName) {
		// The hunk header is not taken into account for patch id calculation
	}

	protected internal override void FormatIndexLine(global::Sharpen.OutputStream o, DiffEntry ent) {
		// The index line is not taken into account for patch id calculation
	}
}
