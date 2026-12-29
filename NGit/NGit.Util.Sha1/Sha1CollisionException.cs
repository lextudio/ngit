/*
 * Copyright (C) 2017, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Util.Sha1;

using Sharpen;
using JGitText = NGit.Internal.JGitText;
using ObjectId = NGit.ObjectId;

/*
 * Thrown by {@link org.eclipse.jgit.util.sha1.SHA1Java} if it detects a likely hash
 * collision.
 *
 * @since 4.7
 */
public class Sha1CollisionException : Sharpen.RuntimeException {
	/*
	 * Initialize with default message.
	 *
	 * @param id
	 *            object whose contents are a hash collision.
	 */
	public Sha1CollisionException(ObjectId id) : base(MessageFormat.Format(JGitText.Get().sha1CollisionDetected, id.Name())) {
	}
}
