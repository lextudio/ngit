/*
 * Copyright (C) 2011, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Transport;

using Sharpen;
using ObjectId = NGit.ObjectId;

/// <summary>
/// Hook invoked by <see cref="UploadPack"/> before during
/// critical phases.
/// </summary>
/// <remarks>
/// If any hook function throws
/// <see cref="ServiceMayNotContinueException"/> then
/// processing stops immediately and the exception is thrown up the call stack.
/// Most phases of UploadPack will try to report the exception's message text to
/// the end-user over the client's protocol connection.
/// </remarks>
[Sharpen.JavaName("PreUploadHook")]
public interface IPreUploadHook {
	internal sealed class PreUploadHook_1 : IPreUploadHook {
		internal PreUploadHook_1() {
		}

		public void OnBeginNegotiateRound<T0_>(UploadPack up, Collection<T0_> wants, int cntOffered) where T0_ : ObjectId {
			// Do nothing.
		}

		public void OnEndNegotiateRound<T0_>(UploadPack up, Collection<T0_> wants, int cntCommon, int cntNotFound, bool ready) where T0_ : ObjectId {
			// Do nothing.
		}

		public void OnSendPack<T0_, T1_>(UploadPack up, Collection<T0_> wants, Collection<T1_> haves) where T0_ : ObjectId where T1_ : ObjectId {
			// Do nothing.
		}
	}

	/// <summary>A simple no-op hook.</summary>
	[Sharpen.JavaName("NULL")] public static readonly IPreUploadHook Null = new PreUploadHook_1();

	/// <summary>Invoked before negotiation round is started.</summary>
	/// <param name="up">the upload pack instance handling the connection.</param>
	/// <param name="wants">the list of wanted objects.</param>
	/// <param name="cntOffered">number of objects the client has offered.</param>
	/// <exception cref="ServiceMayNotContinueException">abort; the message will be sent to the user.</exception>
	void OnBeginNegotiateRound<T0_>(UploadPack up, Collection<T0_> wants, int cntOffered) where T0_ : ObjectId;

	/// <summary>Invoked after a negotiation round is completed.</summary>
	/// <param name="up">the upload pack instance handling the connection.</param>
	/// <param name="wants">the list of wanted objects.</param>
	/// <param name="cntCommon">
	/// number of objects this round found to be common. In a smart
	///            HTTP transaction this includes the objects that were
	///            previously found to be common.
	/// </param>
	/// <param name="cntNotFound">
	/// number of objects in this round the local repository does not
	///            have, but that were offered as potential common bases.
	/// </param>
	/// <param name="ready">
	/// true if a pack is ready to be sent (the commit graph was
	///            successfully cut).
	/// </param>
	/// <exception cref="ServiceMayNotContinueException">abort; the message will be sent to the user.</exception>
	void OnEndNegotiateRound<T0_>(UploadPack up, Collection<T0_> wants, int cntCommon, int cntNotFound, bool ready) where T0_ : ObjectId;

	/// <summary>Invoked just before a pack will be sent to the client.</summary>
	/// <param name="up">the upload pack instance handling the connection.</param>
	/// <param name="wants">
	/// the list of wanted objects. These may be RevObject or
	///            RevCommit if the processed parsed them. Implementors should
	///            not rely on the values being parsed.
	/// </param>
	/// <param name="haves">
	/// the list of common objects. Empty on an initial clone request.
	///            These may be RevObject or RevCommit if the processed parsed
	///            them. Implementors should not rely on the values being parsed.
	/// </param>
	/// <exception cref="ServiceMayNotContinueException">abort; the message will be sent to the user.</exception>
	void OnSendPack<T0_, T1_>(UploadPack up, Collection<T0_> wants, Collection<T1_> haves) where T0_ : ObjectId where T1_ : ObjectId;
}
