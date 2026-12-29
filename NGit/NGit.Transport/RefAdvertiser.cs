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

/*
 * Support for the start of {@link org.eclipse.jgit.transport.UploadPack} and
 * {@link org.eclipse.jgit.transport.ReceivePack}.
 */
public abstract class RefAdvertiser {
	/* Advertiser which frames lines in a {@link PacketLineOut} format. */
	public class PacketLineOutRefAdvertiser : RefAdvertiser {
		internal readonly CharsetEncoder utf8 = StandardCharsets.UTF_8.NewEncoder();

		internal readonly PacketLineOut pckOut;

		internal byte[] binArr = new byte[256];

		internal ByteBuffer binBuf;

		internal char[] chArr = new char[256];

		internal CharBuffer chBuf;

		/*
		 * Create a new advertiser for the supplied stream.
		 *
		 * @param out
		 *            the output stream.
		 */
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

	/*
	 * Initialize this advertiser with a repository for peeling tags.
	 *
	 * @param src
	 *            the repository to read from.
	 */
	public virtual void Init(Repository src) {
		repository = src;
	}

	/*
	 * Set whether this advertiser should use protocol v2
	 *
	 * @param b
	 *            true if this advertiser should advertise using the protocol v2
	 *            format, false otherwise
	 * @since 5.0
	 */
	public virtual void SetUseProtocolV2(bool b) {
		useProtocolV2 = b;
	}

	/*
	 * Toggle tag peeling.
	 * <p>
	 *
	 * This method must be invoked prior to any of the following:
	 * <ul>
	 * <li>{@link #send(Collection)}</li>
	 * </ul>
	 *
	 * @param deref
	 *            true to show the dereferenced value of a tag as the special
	 *            ref <code>$tag^{}</code> ; false to omit it from the output.
	 */
	public virtual void SetDerefTags(bool deref) {
		derefTags = deref;
	}

	/*
	 * Add one protocol capability to the initial advertisement.
	 * <p>
	 * This method must be invoked prior to any of the following:
	 * <ul>
	 * <li>{@link #send(Collection)}</li>
	 * <li>{@link #advertiseHave(AnyObjectId)}</li>
	 * </ul>
	 *
	 * @param name
	 *            the name of a single protocol capability supported by the
	 *            caller. The set of capabilities are sent to the client in the
	 *            advertisement, allowing the client to later selectively enable
	 *            features it recognizes.
	 */
	public virtual void AdvertiseCapability(string name) {
		capablities.Add(name);
	}

	/*
	 * Add one protocol capability with a value ({@code "name=value"}).
	 *
	 * @param name
	 *            name of the capability.
	 * @param value
	 *            value. If null the capability will not be added.
	 * @since 4.0
	 */
	public virtual void AdvertiseCapability(string name, string value) {
		if (value != null) {
			capablities.Add(name + '=' + value);
		}
	}

	/*
	 * Add a symbolic ref to capabilities.
	 * <p>
	 * This method must be invoked prior to any of the following:
	 * <ul>
	 * <li>{@link #send(Collection)}</li>
	 * <li>{@link #advertiseHave(AnyObjectId)}</li>
	 * </ul>
	 *
	 * @param from
	 *            The symbolic ref, e.g. "HEAD"
	 * @param to
	 *            The real ref it points to, e.g. "refs/heads/master"
	 * @since 3.6
	 */
	public virtual void AddSymref(string from, string to) {
		if (useProtocolV2) {
			symrefs.Put(from, to);
		}
		else {
			AdvertiseCapability(GitProtocolConstants.OPTION_SYMREF, from + ':' + to);
		}
	}

	/*
	 * Format an advertisement for the supplied refs.
	 *
	 * @param refs
	 *            zero or more refs to format for the client. The collection is
	 *            sorted before display if necessary, and therefore may appear
	 *            in any order.
	 * @return set of ObjectIds that were advertised to the client.
	 * @throws java.io.IOException
	 *             the underlying output stream failed to write out an
	 *             advertisement record.
	 * @since 5.0
	 */
	public virtual Set<ObjectId> Send(Collection<Ref> refs) {
		foreach (Ref @ref_each in RefComparator.Sort(refs)) {
			Ref @ref = @ref_each;
			// TODO(jrn) revive the SortedMap optimization e.g. by introducing
			// SortedList
			ObjectId objectId = @ref.GetObjectId();
			if (objectId == null) {
				continue;
			}
			if (useProtocolV2) {
				string symrefPart = symrefs.ContainsKey(@ref.GetName()) ? (' ' + GitProtocolConstants.REF_ATTR_SYMREF_TARGET + symrefs.Get(@ref.GetName())) : "";
				//$NON-NLS-1$
				string peelPart = "";
				//$NON-NLS-1$
				if (derefTags) {
					if (!@ref.IsPeeled() && repository != null) {
						@ref = repository.GetRefDatabase().Peel(@ref);
					}
					ObjectId peeledObjectId = @ref.GetPeeledObjectId();
					if (peeledObjectId != null) {
						peelPart = ' ' + GitProtocolConstants.REF_ATTR_PEELED + peeledObjectId.GetName();
					}
				}
				WriteOne(Strings.Chars(objectId.GetName() + " " + @ref.GetName() + symrefPart + peelPart + "\n"));
				//$NON-NLS-1$
				continue;
			}
			AdvertiseAny(objectId, @ref.GetName());
			if (!derefTags) {
				continue;
			}
			if (!@ref.IsPeeled()) {
				if (repository == null) {
					continue;
				}
				@ref = repository.GetRefDatabase().Peel(@ref);
			}
			if (@ref.GetPeeledObjectId() != null) {
				AdvertiseAny(@ref.GetPeeledObjectId(), @ref.GetName() + "^{}");
			}
			//$NON-NLS-1$
		}
		return sent;
	}

	/*
	 * Advertise one object is available using the magic {@code .have}.
	 * <p>
	 * The magic {@code .have} advertisement is not available for fetching by a
	 * client, but can be used by a client when considering a delta base
	 * candidate before transferring data in a push. Within the record created
	 * by this method the ref name is simply the invalid string {@code .have}.
	 *
	 * @param id
	 *            identity of the object that is assumed to exist.
	 * @throws java.io.IOException
	 *             the underlying output stream failed to write out an
	 *             advertisement record.
	 */
	public virtual void AdvertiseHave(AnyObjectId id) {
		AdvertiseAnyOnce(id, ".have");
		//$NON-NLS-1$
	}

	/*
	 * Whether no advertisements have been sent yet.
	 *
	 * @return true if no advertisements have been sent yet.
	 */
	public virtual bool IsEmpty() {
		return first;
	}

	private void AdvertiseAnyOnce(AnyObjectId obj, string refName) {
		if (!sent.Contains(obj)) {
			AdvertiseAny(obj, refName);
		}
	}

	private void AdvertiseAny(AnyObjectId obj, string refName) {
		sent.Add(obj.ToObjectId());
		AdvertiseId(obj, refName);
	}

	/*
	 * Advertise one object under a specific name.
	 * <p>
	 * If the advertised object is a tag, this method does not advertise the
	 * peeled version of it.
	 *
	 * @param id
	 *            the object to advertise.
	 * @param refName
	 *            name of the reference to advertise the object as, can be any
	 *            string not including the NUL byte.
	 * @throws java.io.IOException
	 *             the underlying output stream failed to write out an
	 *             advertisement record.
	 */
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

	/*
	 * Write a single advertisement line.
	 *
	 * @param line
	 *            the advertisement line to be written. The line always ends
	 *            with LF. Never null or the empty string.
	 * @throws java.io.IOException
	 *             the underlying output stream failed to write out an
	 *             advertisement record.
	 */
	protected internal abstract void WriteOne(CharSequence line);

	/*
	 * Mark the end of the advertisements.
	 *
	 * @throws java.io.IOException
	 *             the underlying output stream failed to write out an
	 *             advertisement record.
	 */
	protected internal abstract void End();
}
