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
namespace NGit.Api;

using Sharpen;
using JGitText = NGit.Internal.JGitText;
using Repository = NGit.Repository;

/// <summary>Common superclass of all commands in the package <c>org.eclipse.jgit.api</c></summary>
/// <typeparam name="T">the return type which is expected from <c>call()</c></typeparam>
/// <remarks>
/// <para>
/// This class ensures that all commands fulfill the
/// <c>java.util.concurrent.Callable</c> interface. It also has a property
/// <see cref="GitCommand{T}.repo"/> holding a reference to the git
/// <see cref="Repository"/> this command should work with.
/// </para><para>
/// Finally this class stores a state telling whether it is allowed to call
/// <c>call()</c> on this instance. Instances of
/// <see cref="GitCommand{T}"/> can only be used for one single
/// successful call to <c>call()</c>. Afterwards this instance may not be used
/// anymore to set/modify any properties or to call <c>call()</c> again. This
/// is achieved by setting the <c>callable</c> property to false after the
/// successful execution of <c>call()</c> and to check the state (by calling
/// <see cref="GitCommand{T}.CheckCallable"/>) before setting of properties and inside
/// <c>call()</c>.</para>
/// </remarks>
public abstract class GitCommand<T> : Callable<T> {
	/// <summary>The repository this command is working with</summary>
	protected internal readonly global::NGit.Repository repo;

	/// <summary>
	/// a state which tells whether it is allowed to call <c>call()</c> on this
	/// instance.
	/// </summary>
	internal AtomicBoolean callable = new AtomicBoolean(true);

	/// <summary>Creates a new command which interacts with a single repository</summary>
	/// <param name="repo">
	/// the <see cref="global::NGit.Repository"/> this command
	///            should interact with
	/// </param>
	protected internal GitCommand(global::NGit.Repository repo) {
		this.repo = repo;
	}

	/// <summary>Get repository this command is working on</summary>
	/// <value>
	/// the <see cref="global::NGit.Repository"/> this command is
	///         interacting with
	/// </value>
	public virtual global::NGit.Repository Repository => repo;

	/// <summary>
	/// Set's the state which tells whether it is allowed to call <c>call()</c>
	/// on this instance. <see cref="GitCommand{T}.CheckCallable"/> will throw an exception when
	/// called and this property is set to <c>false</c>
	/// </summary>
	/// <param name="callable">
	/// if <c>true</c> it is allowed to call <c>call()</c> on
	///            this instance.
	/// </param>
	protected internal virtual void SetCallable(bool callable) {
		this.callable.Set(callable);
	}

	/// <summary>
	/// Checks that the property <c>callable</c> is <c>true</c>. If not then
	/// an <see cref="System.InvalidOperationException"/> is thrown
	/// </summary>
	/// <exception cref="System.InvalidOperationException">
	/// when this method is called and the property <c>callable</c>
	///             is <c>false</c>
	/// </exception>
	protected internal virtual void CheckCallable() {
		if (!callable.Get()) {
			throw new System.InvalidOperationException(MessageFormat.Format(JGitText.Get().commandWasCalledInTheWrongState, this.GetType().GetName()));
		}
	}

	/// <summary>Execute the command</summary>
	public abstract T Call();
}
