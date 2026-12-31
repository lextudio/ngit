/*
 * Copyright (C) 2008-2010, Google Inc.
 * Copyright (C) 2008, Shawn O. Pearce <spearce@spearce.org> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Treewalk;

using Sharpen;
using AnyObjectId = NGit.AnyObjectId;
using AttributesNode = NGit.Attributes.AttributesNode;
using AttributesRule = NGit.Attributes.AttributesRule;
using Constants = NGit.Constants;
using FileMode = NGit.FileMode;
using IncorrectObjectTypeException = NGit.Errors.IncorrectObjectTypeException;
using MissingObjectException = NGit.Errors.MissingObjectException;
using MutableObjectId = NGit.MutableObjectId;
using ObjectId = NGit.ObjectId;
using ObjectReader = NGit.ObjectReader;

/// <summary>Parses raw Git trees from the canonical semi-text/semi-binary format.</summary>
public class CanonicalTreeParser : AbstractTreeIterator {
	[Sharpen.JavaName("EMPTY")] private static readonly byte[] Empty = new byte[] {  };

	[Sharpen.JavaName("ATTRS")] private static readonly byte[] Attrs = Constants.Encode(Constants.DotGitAttributes);

	private byte[] raw;

	/// <summary>First offset within <c>raw</c> of the prior entry.</summary>
	private int prevPtr;

	/// <summary>First offset within <c>raw</c> of the current entry's data.</summary>
	private int currPtr;

	/// <summary>Offset one past the current entry (first byte of next entry).</summary>
	private int nextPtr;

	/// <summary>Create a new parser.</summary>
	public CanonicalTreeParser() {
		Reset(Empty);
	}

	/// <summary>Create a new parser for a tree appearing in a subset of a repository.</summary>
	/// <param name="prefix">
	/// position of this iterator in the repository tree. The value
	///            may be null or the empty array to indicate the prefix is the
	///            root of the repository. A trailing slash ('/') is
	///            automatically appended if the prefix does not end in '/'.
	/// </param>
	/// <param name="reader">reader to load the tree data from.</param>
	/// <param name="treeId">
	/// identity of the tree being parsed; used only in exception
	///            messages if data corruption is found.
	/// </param>
	/// <exception cref="MissingObjectException">the object supplied is not available from the repository.</exception>
	/// <exception cref="IncorrectObjectTypeException">
	/// the object supplied as an argument is not actually a tree and
	///             cannot be parsed as though it were a tree.
	/// </exception>
	/// <exception cref="System.IO.IOException">a loose object or pack file could not be read.</exception>
	public CanonicalTreeParser(byte[] prefix, ObjectReader reader, AnyObjectId treeId) : base(prefix) {
		Reset(reader, treeId);
	}

	private CanonicalTreeParser(CanonicalTreeParser p) : base(p) {
	}

	/// <summary>Get the parent of this tree parser.</summary>
	/// <value>the parent of this tree parser.</value>
	/// <remarks>Deprecated. internal use only</remarks>
	public virtual CanonicalTreeParser Parent => (CanonicalTreeParser)parent;

	/// <summary>Reset this parser to walk through the given tree data.</summary>
	/// <param name="treeData">the raw tree content.</param>
	public virtual void Reset(byte[] treeData) {
		attributesNode = null;
		raw = treeData;
		prevPtr = -1;
		currPtr = 0;
		if (Eof()) {
			nextPtr = 0;
		}
		else {
			ParseEntry();
		}
	}

	/// <summary>Reset this parser to walk through the given tree.</summary>
	/// <param name="reader">reader to use during repository access.</param>
	/// <param name="id">
	/// identity of the tree being parsed; used only in exception
	///            messages if data corruption is found.
	/// </param>
	/// <returns>the root level parser.</returns>
	/// <exception cref="MissingObjectException">the object supplied is not available from the repository.</exception>
	/// <exception cref="IncorrectObjectTypeException">
	/// the object supplied as an argument is not actually a tree and
	///             cannot be parsed as though it were a tree.
	/// </exception>
	/// <exception cref="System.IO.IOException">a loose object or pack file could not be read.</exception>
	public virtual CanonicalTreeParser ResetRoot(ObjectReader reader, AnyObjectId id) {
		CanonicalTreeParser p = this;
		while (p.parent != null) {
			p = (CanonicalTreeParser)p.parent;
		}
		p.Reset(reader, id);
		return p;
	}

	/// <summary>Get this iterator, or its parent, if the tree is at eof.</summary>
	/// <returns>this iterator, or its parent, if the tree is at eof.</returns>
	public virtual CanonicalTreeParser Next() {
		CanonicalTreeParser p = this;
		for (; ; ) {
			if (p.nextPtr == p.raw.Length) {
				// This parser has reached EOF, return to the parent.
				if (p.parent == null) {
					p.currPtr = p.nextPtr;
					return p;
				}
				p = (CanonicalTreeParser)p.parent;
				continue;
			}
			p.prevPtr = p.currPtr;
			p.currPtr = p.nextPtr;
			p.ParseEntry();
			return p;
		}
	}

	/// <summary>Reset this parser to walk through the given tree.</summary>
	/// <param name="reader">reader to use during repository access.</param>
	/// <param name="id">
	/// identity of the tree being parsed; used only in exception
	///            messages if data corruption is found.
	/// </param>
	/// <exception cref="MissingObjectException">the object supplied is not available from the repository.</exception>
	/// <exception cref="IncorrectObjectTypeException">
	/// the object supplied as an argument is not actually a tree and
	///             cannot be parsed as though it were a tree.
	/// </exception>
	/// <exception cref="System.IO.IOException">a loose object or pack file could not be read.</exception>
	public virtual void Reset(ObjectReader reader, AnyObjectId id) {
		Reset(reader.Open(id, Constants.ObjTree).CachedBytes);
	}

	public override CanonicalTreeParser CreateSubtreeIterator(ObjectReader reader, MutableObjectId idBuffer) {
		idBuffer.FromRaw(IdBuffer(), IdOffset());
		if (!FileMode.Tree.Equals(mode)) {
			ObjectId me = idBuffer.ToObjectId();
			throw new IncorrectObjectTypeException(me, Constants.TypeTree);
		}
		return CreateSubtreeIterator0(reader, idBuffer);
	}

	/// <summary>Back door to quickly create a subtree iterator for any subtree.</summary>
	/// <param name="reader">reader to load the tree data from.</param>
	/// <param name="id">ObjectId of the tree to open.</param>
	/// <returns>a new parser that walks over the current subtree.</returns>
	/// <exception cref="System.IO.IOException">a loose object or pack file could not be read.</exception>
	/// <remarks>
	/// Don't use this unless you are ObjectWalk. The method is meant to be
	/// called only once the current entry has been identified as a tree and its
	/// identity has been converted into an ObjectId.
	/// </remarks>
	public CanonicalTreeParser CreateSubtreeIterator0(ObjectReader reader, AnyObjectId id) {
		CanonicalTreeParser p = new CanonicalTreeParser(this);
		p.Reset(reader, id);
		return p;
	}

	public override CanonicalTreeParser CreateSubtreeIterator(ObjectReader reader) {
		return CreateSubtreeIterator(reader, new MutableObjectId());
	}

	public override bool HasId() {
		return true;
	}

	public override byte[] IdBuffer() {
		return raw;
	}

	public override int IdOffset() {
		return nextPtr - Constants.ObjectIdLength;
	}

	public override void Reset() {
		if (!First()) {
			Reset(raw);
		}
	}

	public override bool First() {
		return currPtr == 0;
	}

	public override bool Eof() {
		return currPtr == raw.Length;
	}

	public override void Next(int delta) {
		if (delta == 1) {
			// Moving forward one is the most common case.
			//
			prevPtr = currPtr;
			currPtr = nextPtr;
			if (!Eof()) {
				ParseEntry();
			}
			return;
		}
		// Fast skip over records, then parse the last one.
		//
		int end = raw.Length;
		int ptr = nextPtr;
		while (--delta > 0 && ptr != end) {
			prevPtr = ptr;
			while (raw[ptr] != 0) {
				ptr++;
			}
			ptr += Constants.ObjectIdLength + 1;
		}
		if (delta != 0) {
			throw new System.IndexOutOfRangeException(Throwables.TextOf(delta));
		}
		currPtr = ptr;
		if (!Eof()) {
			ParseEntry();
		}
	}

	public override void Back(int delta) {
		if (delta == 1 && 0 <= prevPtr) {
			// Moving back one is common in NameTreeWalk, as the average tree
			// won't have D/F type conflicts to study.
			//
			currPtr = prevPtr;
			prevPtr = -1;
			if (!Eof()) {
				ParseEntry();
			}
			return;
		}
		else if (delta <= 0) {
			throw new System.IndexOutOfRangeException(Throwables.TextOf(delta));
		}
		// Fast skip through the records, from the beginning of the tree.
		// There is no reliable way to read the tree backwards, so we must
		// parse all over again from the beginning. We hold the last "delta"
		// positions in a buffer, so we can find the correct position later.
		//
		int[] trace = new int[delta + 1];
		Arrays.Fill(trace, -1);
		int ptr = 0;
		while (ptr != currPtr) {
			JavaSystem.Arraycopy(trace, 1, trace, 0, delta);
			trace[delta] = ptr;
			while (raw[ptr] != 0) {
				ptr++;
			}
			ptr += Constants.ObjectIdLength + 1;
		}
		if (trace[1] == -1) {
			throw new System.IndexOutOfRangeException(Throwables.TextOf(delta));
		}
		prevPtr = trace[0];
		currPtr = trace[1];
		ParseEntry();
	}

	private void ParseEntry() {
		int ptr = currPtr;
		byte c = raw[ptr++];
		int tmp = (sbyte)c - '0';
		for (; ; ) {
			c = raw[ptr++];
			if (' ' == c) {
				break;
			}
			tmp <<= 3;
			tmp += (sbyte)c - '0';
		}
		mode = tmp;
		tmp = pathOffset;
		for (; ; tmp++) {
			c = raw[ptr++];
			if (c == 0) {
				break;
			}
			if (tmp >= path.Length) {
				GrowPath(tmp);
			}
			path[tmp] = c;
		}
		pathLen = tmp;
		nextPtr = ptr + Constants.ObjectIdLength;
	}

	/// <summary>
	/// Retrieve the <see cref="AttributesNode"/> for the
	/// current entry.
	/// </summary>
	/// <param name="reader">
	/// <see cref="ObjectReader"/> used to parse the
	///            .gitattributes entry.
	/// </param>
	/// <returns>
	/// <see cref="AttributesNode"/> for the
	///         current entry.
	/// </returns>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	public virtual AttributesNode GetEntryAttributesNode(ObjectReader reader) {
		if (attributesNode == null) {
			attributesNode = FindAttributes(reader);
		}
		return attributesNode.Rules.IsEmpty() ? null : attributesNode;
	}

	private AttributesNode FindAttributes(ObjectReader reader) {
		CanonicalTreeParser itr = new CanonicalTreeParser();
		itr.Reset(raw);
		if (itr.FindFile(Attrs)) {
			return LoadAttributes(reader, itr.GetEntryObjectId());
		}
		return NoAttributes();
	}

	private static AttributesNode LoadAttributes(ObjectReader reader, AnyObjectId id) {
		AttributesNode r = new AttributesNode();
		using (InputStream @in = reader.Open(id, Constants.ObjBlob).OpenStream())
		{
			r.Parse(@in);
		}
		return r.Rules.IsEmpty() ? NoAttributes() : r;
	}

	private static AttributesNode NoAttributes() {
		return new AttributesNode(Collections.EmptyList<AttributesRule>());
	}
}
