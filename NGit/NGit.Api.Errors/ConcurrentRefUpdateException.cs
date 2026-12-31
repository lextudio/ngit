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
using JGitText = NGit.Internal.JGitText;
using RefUpdate = NGit.RefUpdate;

/// <summary>
/// Exception thrown when a command wants to update a ref but failed because
/// another process is accessing (or even also updating) the ref.
/// </summary>
/// <seealso cref="RefUpdate.Result.LOCK_FAILURE"/>
public class ConcurrentRefUpdateException : GitAPIException {
	private RefUpdate.Result rc;

	private global::NGit.Ref @ref;

	/// <summary>Constructor for ConcurrentRefUpdateException.</summary>
	/// <param name="message">error message</param>
	/// <param name="ref">a <see cref="global::NGit.Ref"/></param>
	/// <param name="rc">a <see cref="RefUpdate.Result"/></param>
	/// <param name="cause">a <c>java.lang.Throwable</c></param>
	public ConcurrentRefUpdateException(string message, global::NGit.Ref @ref, RefUpdate.Result rc, System.Exception cause) : base((rc == null) ? message : message + ". " + MessageFormat.Format(JGitText.Get().refUpdateReturnCodeWas, rc), cause) {
		//$NON-NLS-1$
		this.rc = rc;
		this.@ref = @ref;
	}

	/// <summary>Constructor for ConcurrentRefUpdateException.</summary>
	/// <param name="message">error message</param>
	/// <param name="ref">a <see cref="global::NGit.Ref"/></param>
	/// <param name="rc">a <see cref="RefUpdate.Result"/></param>
	public ConcurrentRefUpdateException(string message, global::NGit.Ref @ref, RefUpdate.Result rc) : base((rc == null) ? message : message + ". " + MessageFormat.Format(JGitText.Get().refUpdateReturnCodeWas, rc)) {
		//$NON-NLS-1$
		this.rc = rc;
		this.@ref = @ref;
	}

	/// <summary>Get <c>Ref</c></summary>
	/// <value>
	/// the <see cref="global::NGit.Ref"/> which was tried to by
	///         updated
	/// </value>
	public virtual global::NGit.Ref Ref => @ref;

	/// <summary>Get result</summary>
	/// <value>
	/// the result which was returned by
	///         <see cref="RefUpdate.Update"/> and which caused
	///         this error
	/// </value>
	public virtual RefUpdate.Result Result => rc;
}
