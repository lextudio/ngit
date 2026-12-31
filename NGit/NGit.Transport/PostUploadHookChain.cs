/*
 * Copyright (C) 2015, Google Inc.
 *
 * This program and the accompanying materials are made available
 * under the terms of the Eclipse Distribution License v1.0 which
 * accompanies this distribution, is reproduced below, and is
 * available at http://www.eclipse.org/org/documents/edl-v10.php
 *
 * All rights reserved.
 *
 * Redistribution and use in source and binary forms, with or
 * without modification, are permitted provided that the following
 * conditions are met:
 *
 * - Redistributions of source code must retain the above copyright
 *   notice, this list of conditions and the following disclaimer.
 *
 * - Redistributions in binary form must reproduce the above
 *   copyright notice, this list of conditions and the following
 *   disclaimer in the documentation and/or other materials provided
 *   with the distribution.
 *
 * - Neither the name of the Eclipse Foundation, Inc. nor the
 *   names of its contributors may be used to endorse or promote
 *   products derived from this software without specific prior
 *   written permission.
 *
 * THIS SOFTWARE IS PROVIDED BY THE COPYRIGHT HOLDERS AND
 * CONTRIBUTORS "AS IS" AND ANY EXPRESS OR IMPLIED WARRANTIES,
 * INCLUDING, BUT NOT LIMITED TO, THE IMPLIED WARRANTIES
 * OF MERCHANTABILITY AND FITNESS FOR A PARTICULAR PURPOSE
 * ARE DISCLAIMED. IN NO EVENT SHALL THE COPYRIGHT OWNER OR
 * CONTRIBUTORS BE LIABLE FOR ANY DIRECT, INDIRECT, INCIDENTAL,
 * SPECIAL, EXEMPLARY, OR CONSEQUENTIAL DAMAGES (INCLUDING, BUT
 * NOT LIMITED TO, PROCUREMENT OF SUBSTITUTE GOODS OR SERVICES;
 * LOSS OF USE, DATA, OR PROFITS; OR BUSINESS INTERRUPTION) HOWEVER
 * CAUSED AND ON ANY THEORY OF LIABILITY, WHETHER IN CONTRACT,
 * STRICT LIABILITY, OR TORT (INCLUDING NEGLIGENCE OR OTHERWISE)
 * ARISING IN ANY WAY OUT OF THE USE OF THIS SOFTWARE, EVEN IF
 * ADVISED OF THE POSSIBILITY OF SUCH DAMAGE.
 */
namespace NGit.Transport;

using Sharpen;
using PackStatistics = NGit.Storage.Pack.PackStatistics;

/// <summary>
/// <see cref="IPostUploadHook"/> that delegates to a list of
/// other hooks.
/// </summary>
/// <remarks>Hooks are run in the order passed to the constructor.</remarks>
public class PostUploadHookChain : IPostUploadHook {
	private readonly List<IPostUploadHook> hooks;

	/// <summary>Create a new hook chaining the given hooks together.</summary>
	/// <param name="hooks">hooks to execute, in order.</param>
	/// <returns>a new chain of the given hooks.</returns>
	public static IPostUploadHook NewChain(List<IPostUploadHook> hooks) {
		List<IPostUploadHook> newHooks = hooks.Stream().Filter(new PredicateLambda<IPostUploadHook>((hook) => !hook.Equals(IPostUploadHook.Null))).Collect<List<IPostUploadHook>, object>(Collectors.ToList<IPostUploadHook>());
		if (newHooks.IsEmpty()) {
			return IPostUploadHook.Null;
		}
		else if (newHooks.Size() == 1) {
			return newHooks.Get(0);
		}
		else {
			return new PostUploadHookChain(newHooks);
		}
	}

	public virtual void OnPostUpload(PackStatistics stats) {
		foreach (IPostUploadHook hook in hooks) {
			hook.OnPostUpload(stats);
		}
	}

	private PostUploadHookChain(List<IPostUploadHook> hooks) {
		this.hooks = Collections.UnmodifiableList<IPostUploadHook>(hooks);
	}
}
