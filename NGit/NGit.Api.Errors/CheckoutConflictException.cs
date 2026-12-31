/*
 * Copyright (C) 2010, Christian Halstrick <christian.halstrick@sap.com> and
 * other copyright owners as documented in the project's IP log.
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v1.0 which accompanies this
 * distribution, is reproduced below, and is available at
 * http://www.eclipse.org/org/documents/edl-v10.php
 *
 * All rights reserved.
 *
 * Redistribution and use in source and binary forms, with or without
 * modification, are permitted provided that the following conditions are met:
 *
 * - Redistributions of source code must retain the above copyright notice, this
 * list of conditions and the following disclaimer.
 *
 * - Redistributions in binary form must reproduce the above copyright notice,
 * this list of conditions and the following disclaimer in the documentation
 * and/or other materials provided with the distribution.
 *
 * - Neither the name of the Eclipse Foundation, Inc. nor the names of its
 * contributors may be used to endorse or promote products derived from this
 * software without specific prior written permission.
 *
 * THIS SOFTWARE IS PROVIDED BY THE COPYRIGHT HOLDERS AND CONTRIBUTORS "AS IS"
 * AND ANY EXPRESS OR IMPLIED WARRANTIES, INCLUDING, BUT NOT LIMITED TO, THE
 * IMPLIED WARRANTIES OF MERCHANTABILITY AND FITNESS FOR A PARTICULAR PURPOSE
 * ARE DISCLAIMED. IN NO EVENT SHALL THE COPYRIGHT OWNER OR CONTRIBUTORS BE
 * LIABLE FOR ANY DIRECT, INDIRECT, INCIDENTAL, SPECIAL, EXEMPLARY, OR
 * CONSEQUENTIAL DAMAGES (INCLUDING, BUT NOT LIMITED TO, PROCUREMENT OF
 * SUBSTITUTE GOODS OR SERVICES; LOSS OF USE, DATA, OR PROFITS; OR BUSINESS
 * INTERRUPTION) HOWEVER CAUSED AND ON ANY THEORY OF LIABILITY, WHETHER IN
 * CONTRACT, STRICT LIABILITY, OR TORT (INCLUDING NEGLIGENCE OR OTHERWISE)
 * ARISING IN ANY WAY OUT OF THE USE OF THIS SOFTWARE, EVEN IF ADVISED OF THE
 * POSSIBILITY OF SUCH DAMAGE.
 */
namespace NGit.Api.Errors;

using Sharpen;

/// <summary>
/// Exception thrown when a command can't succeed because of unresolved
/// conflicts.
/// </summary>
public class CheckoutConflictException : GitAPIException {
	private List<string> conflictingPaths;

	/// <summary>Translate internal exception to API exception</summary>
	/// <param name="conflictingPaths">list of conflicting paths</param>
	/// <param name="e">
	/// a <see cref="global::NGit.Errors.CheckoutConflictException"/>
	///            exception
	/// </param>
	public CheckoutConflictException(List<string> conflictingPaths, global::NGit.Errors.CheckoutConflictException e) : base(e.Message, e) {
		this.conflictingPaths = conflictingPaths;
	}

	internal CheckoutConflictException(string message, System.Exception cause) : base(message, cause) {
	}

	internal CheckoutConflictException(string message, List<string> conflictingPaths, System.Exception cause) : base(message, cause) {
		this.conflictingPaths = conflictingPaths;
	}

	internal CheckoutConflictException(string message) : base(message) {
	}

	internal CheckoutConflictException(string message, List<string> conflictingPaths) : base(message) {
		this.conflictingPaths = conflictingPaths;
	}

	/// <summary>Get conflicting paths</summary>
	/// <value>all the paths where unresolved conflicts have been detected</value>
	public virtual List<string> ConflictingPaths => conflictingPaths;

	/// <summary>Adds a new conflicting path</summary>
	/// <param name="conflictingPath">the new conflicting path</param>
	/// <returns><c>this</c></returns>
	internal virtual CheckoutConflictException AddConflictingPath(string conflictingPath) {
		if (conflictingPaths == null) {
			conflictingPaths = new ArrayList<string>();
		}
		conflictingPaths.Add(conflictingPath);
		return this;
	}
}
