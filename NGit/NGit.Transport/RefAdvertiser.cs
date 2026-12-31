/*
 * Copyright (C) 2008, 2020 Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Transport;

using Sharpen;
using AnyObjectId = NGit.AnyObjectId;
using Constants = NGit.Constants;
using ObjectId = NGit.ObjectId;
using Ref = NGit.Ref;
using RefComparator = NGit.RefComparator;
using Repository = NGit.Repository;

/// <summary>
/// Support for the start of <see cref="UploadPack"/> and
/// <see cref="ReceivePack"/>.
/// </summary>
public abstract class RefAdvertiser {
	/// <summary>Advertiser which frames lines in a <see cref="PacketLineOut"/> format.</summary>
	public class PacketLineOutRefAdvertiser : RefAdvertiser {
		internal readonly CharsetEncoder utf8 = StandardCharsets.UTF_8.NewEncoder();

		internal readonly PacketLineOut pckOut;

		internal byte[] binArr = new byte[256];

		internal ByteBuffer binBuf;

		internal char[] chArr = new char[256];

		internal CharBuffer chBuf;

		/// <summary>Create a new advertiser for the supplied stream.</summary>
		/// <param name="out">the output stream.</param>
		public PacketLineOutRefAdvertiser(PacketLineOut @out) {
			Init_();
			pckOut = @out;
		}

		public override void AdvertiseId(AnyObjectId id, string refName) {
			id.CopyTo(binArr, 0);
			binArr[Constants.OBJECT_ID_STRING_LENGTH] = unchecked((byte)(' '));
			binBuf.Position(Constants.OBJECT_ID_STRING_LENGTH + 1);
			Append(refName);
			if (first) {
				first = false;
				if (!capablities.IsEmpty()) {
					Append('\u0000');
					foreach (string cap in capablities) {
						Append(' ');
						Append(cap);
					}
				}
			}
			Append('\n');
			pckOut.WritePacket(binArr, 0, binBuf.Position());
		}

		internal void Append(string str) {
			int n = str.Length;
			if (n > chArr.Length) {
				chArr = new char[n + 256];
				chBuf = CharBuffer.Wrap(chArr);
			}
			str.GetChars(0, n, chArr, 0);
			chBuf.Position(0).Limit(n);
			utf8.Reset();
			for (; ; ) {
				CoderResult cr = utf8.Encode(chBuf, binBuf, true);
				if (cr.IsOverflow()) {
					Grow();
				}
				else if (cr.IsUnderflow()) {
					break;
				}
				else {
					cr.ThrowException();
				}
			}
		}

		internal void Append(int b) {
			if (!binBuf.HasRemaining()) {
				Grow();
			}
			binBuf.Put((byte)b);
		}

		internal void Grow() {
			int cnt = binBuf.Position();
			byte[] tmp = new byte[binArr.Length << 1];
			JavaSystem.Arraycopy(binArr, 0, tmp, 0, cnt);
			binArr = tmp;
			binBuf = ByteBuffer.Wrap(binArr);
			binBuf.Position(cnt);
		}

		protected internal override void WriteOne(CharSequence line) {
			pckOut.WriteString(line.ToString());
		}

		protected internal override void End() {
			pckOut.End();
		}

		private void Init_() {
			binBuf = ByteBuffer.Wrap(binArr);
			chBuf = CharBuffer.Wrap(chArr);
		}
	}

	private readonly StringBuilder tmpLine = new StringBuilder(100);

	private readonly char[] tmpId = new char[Constants.OBJECT_ID_STRING_LENGTH];

	internal readonly Set<string> capablities = new LinkedHashSet<string>();

	private readonly Set<ObjectId> sent = new HashSet<ObjectId>();

	private Repository repository;

	private bool derefTags;

	internal bool first = true;

	private bool useProtocolV2;

	/* only used in protocol v2 */
	private readonly Map<string, string> symrefs = new HashMap<string, string>();

	/// <summary>Initialize this advertiser with a repository for peeling tags.</summary>
	/// <param name="src">the repository to read from.</param>
	public virtual void Init(Repository src) {
		repository = src;
	}

	/// <summary>Set whether this advertiser should use protocol v2</summary>
	/// <param name="b">
	/// true if this advertiser should advertise using the protocol v2
	///            format, false otherwise
	/// </param>
	public virtual void SetUseProtocolV2(bool b) {
		useProtocolV2 = b;
	}

	/// <summary>Toggle tag peeling.</summary>
	/// <param name="deref">
	/// true to show the dereferenced value of a tag as the special
	///            ref <c>$tag^{}</c> ; false to omit it from the output.
	/// </param>
	/// <remarks>
	/// <para>
	///
	/// This method must be invoked prior to any of the following:
	/// </para><list type="bullet">
	/// <item><description><see cref="RefAdvertiser.Send"/></description></item>
	/// </list>
	/// </remarks>
	public virtual void SetDerefTags(bool deref) {
		derefTags = deref;
	}

	/// <summary>Add one protocol capability to the initial advertisement.</summary>
	/// <param name="name">
	/// the name of a single protocol capability supported by the
	///            caller. The set of capabilities are sent to the client in the
	///            advertisement, allowing the client to later selectively enable
	///            features it recognizes.
	/// </param>
	/// <remarks>
	/// <para>
	/// This method must be invoked prior to any of the following:
	/// </para><list type="bullet">
	/// <item><description><see cref="RefAdvertiser.Send"/></description></item>
	/// <item><description><see cref="RefAdvertiser.AdvertiseHave"/></description></item>
	/// </list>
	/// </remarks>
	public virtual void AdvertiseCapability(string name) {
		capablities.Add(name);
	}

	/// <summary>Add one protocol capability with a value (<c>"name=value"</c>).</summary>
	/// <param name="name">name of the capability.</param>
	/// <param name="value">value. If null the capability will not be added.</param>
	public virtual void AdvertiseCapability(string name, string value) {
		if (value != null) {
			capablities.Add(name + '=' + value);
		}
	}

	/// <summary>Add a symbolic ref to capabilities.</summary>
	/// <param name="from">The symbolic ref, e.g. "HEAD"</param>
	/// <param name="to">The real ref it points to, e.g. "refs/heads/master"</param>
	/// <remarks>
	/// <para>
	/// This method must be invoked prior to any of the following:
	/// </para><list type="bullet">
	/// <item><description><see cref="RefAdvertiser.Send"/></description></item>
	/// <item><description><see cref="RefAdvertiser.AdvertiseHave"/></description></item>
	/// </list>
	/// </remarks>
	public virtual void AddSymref(string from, string to) {
		if (useProtocolV2) {
			symrefs.Put(from, to);
		}
		else {
			AdvertiseCapability(GitProtocolConstants.OPTION_SYMREF, from + ':' + to);
		}
	}

	/// <summary>Format an advertisement for the supplied refs.</summary>
	/// <param name="refs">
	/// zero or more refs to format for the client. The collection is
	///            sorted before display if necessary, and therefore may appear
	///            in any order.
	/// </param>
	/// <returns>set of ObjectIds that were advertised to the client.</returns>
	/// <exception cref="System.IO.IOException">
	/// the underlying output stream failed to write out an
	///             advertisement record.
	/// </exception>
	public virtual Set<ObjectId> Send(Collection<Ref> refs) {
		foreach (Ref @ref_each in RefComparator.Sort(refs)) {
			Ref @ref = @ref_each;
			// TODO(jrn) revive the SortedMap optimization e.g. by introducing
			// SortedList
			ObjectId objectId = @ref.ObjectId;
			if (objectId == null) {
				continue;
			}
			if (useProtocolV2) {
				string symrefPart = symrefs.ContainsKey(@ref.Name) ? (' ' + GitProtocolConstants.REF_ATTR_SYMREF_TARGET + symrefs.Get(@ref.Name)) : "";
				//$NON-NLS-1$
				string peelPart = "";
				//$NON-NLS-1$
				if (derefTags) {
					if (!@ref.IsPeeled && repository != null) {
						@ref = repository.RefDatabase.Peel(@ref);
					}
					ObjectId peeledObjectId = @ref.PeeledObjectId;
					if (peeledObjectId != null) {
						peelPart = ' ' + GitProtocolConstants.REF_ATTR_PEELED + peeledObjectId.GetName();
					}
				}
				WriteOne(Strings.Chars(objectId.GetName() + " " + @ref.Name + symrefPart + peelPart + "\n"));
				//$NON-NLS-1$
				continue;
			}
			AdvertiseAny(objectId, @ref.Name);
			if (!derefTags) {
				continue;
			}
			if (!@ref.IsPeeled) {
				if (repository == null) {
					continue;
				}
				@ref = repository.RefDatabase.Peel(@ref);
			}
			if (@ref.PeeledObjectId != null) {
				AdvertiseAny(@ref.PeeledObjectId, @ref.Name + "^{}");
			}
			//$NON-NLS-1$
		}
		return sent;
	}

	/// <summary>Advertise one object is available using the magic <c>.have</c>.</summary>
	/// <param name="id">identity of the object that is assumed to exist.</param>
	/// <exception cref="System.IO.IOException">
	/// the underlying output stream failed to write out an
	///             advertisement record.
	/// </exception>
	/// <remarks>
	/// The magic <c>.have</c> advertisement is not available for fetching by a
	/// client, but can be used by a client when considering a delta base
	/// candidate before transferring data in a push. Within the record created
	/// by this method the ref name is simply the invalid string <c>.have</c>.
	/// </remarks>
	public virtual void AdvertiseHave(AnyObjectId id) {
		AdvertiseAnyOnce(id, ".have");
		//$NON-NLS-1$
	}

	/// <summary>Whether no advertisements have been sent yet.</summary>
	/// <value>true if no advertisements have been sent yet.</value>
	public virtual bool IsEmpty => first;

	private void AdvertiseAnyOnce(AnyObjectId obj, string refName) {
		if (!sent.Contains(obj)) {
			AdvertiseAny(obj, refName);
		}
	}

	private void AdvertiseAny(AnyObjectId obj, string refName) {
		sent.Add(obj.ToObjectId());
		AdvertiseId(obj, refName);
	}

	/// <summary>Advertise one object under a specific name.</summary>
	/// <param name="id">the object to advertise.</param>
	/// <param name="refName">
	/// name of the reference to advertise the object as, can be any
	///            string not including the NUL byte.
	/// </param>
	/// <exception cref="System.IO.IOException">
	/// the underlying output stream failed to write out an
	///             advertisement record.
	/// </exception>
	/// <remarks>
	/// If the advertised object is a tag, this method does not advertise the
	/// peeled version of it.
	/// </remarks>
	public virtual void AdvertiseId(AnyObjectId id, string refName) {
		tmpLine.SetLength(0);
		id.CopyTo(tmpId, tmpLine);
		tmpLine.Append(' ');
		tmpLine.Append(refName);
		if (first) {
			first = false;
			if (!capablities.IsEmpty()) {
				tmpLine.Append('\u0000');
				foreach (string capName in capablities) {
					tmpLine.Append(' ');
					tmpLine.Append(capName);
				}
				tmpLine.Append(' ');
			}
		}
		tmpLine.Append('\n');
		WriteOne(tmpLine);
	}

	/// <summary>Write a single advertisement line.</summary>
	/// <param name="line">
	/// the advertisement line to be written. The line always ends
	///            with LF. Never null or the empty string.
	/// </param>
	/// <exception cref="System.IO.IOException">
	/// the underlying output stream failed to write out an
	///             advertisement record.
	/// </exception>
	protected internal abstract void WriteOne(CharSequence line);

	/// <summary>Mark the end of the advertisements.</summary>
	/// <exception cref="System.IO.IOException">
	/// the underlying output stream failed to write out an
	///             advertisement record.
	/// </exception>
	protected internal abstract void End();
}
