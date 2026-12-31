/*
 * Copyright (C) 2010, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Notes;

using Sharpen;
using AnyObjectId = NGit.AnyObjectId;
using ObjectId = NGit.ObjectId;

/// <summary>In-memory representation of a single note attached to one object.</summary>
public class Note : ObjectId {
	private ObjectId data;

	/// <summary>A Git note about the object referenced by <c>noteOn</c>.</summary>
	/// <param name="noteOn">the object that has a note attached to it.</param>
	/// <param name="noteData">the actual note data contained in this note</param>
	public Note(AnyObjectId noteOn, ObjectId noteData) : base(noteOn) {
		data = noteData;
	}

	/// <summary>Get the note content.</summary>
	/// <value>the note content.</value>
	public virtual ObjectId Data => data;

	internal virtual void SetData(ObjectId newData) {
		data = newData;
	}

	public override string ToString() {
		return "Note[" + Name() + " -> " + data.Name() + "]";
	}
}
