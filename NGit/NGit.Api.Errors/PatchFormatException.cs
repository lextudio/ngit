/*
 * Copyright (C) 2012, IBM Corporation and others. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Api.Errors;

using Sharpen;
using FormatError = NGit.Patch.FormatError;
using JGitText = NGit.Internal.JGitText;

/// <summary>Exception thrown when applying a patch fails due to an invalid format</summary>
public class PatchFormatException : GitAPIException {
	private List<FormatError> errors;

	/// <summary>Constructor for PatchFormatException</summary>
	/// <param name="errors">a <c>java.util.List</c> of <see cref="FormatError"/>s</param>
	public PatchFormatException(List<FormatError> errors) : base(MessageFormat.Format(JGitText.Get().patchFormatException, errors)) {
		this.errors = errors;
	}

	/// <summary>Get list of errors</summary>
	/// <value>all the errors where unresolved conflicts have been detected</value>
	public virtual List<FormatError> Errors => errors;
}
