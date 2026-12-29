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

/*
 * In-memory representation of a single note attached to one object.
 */
public class Note : ObjectId {
	private ObjectId data;

	/*
	 * A Git note about the object referenced by {@code noteOn}.
	 *
	 * @param noteOn
	 *            the object that has a note attached to it.
	 * @param noteData
	 *            the actual note data contained in this note
	 */
	public Note(AnyObjectId noteOn, ObjectId noteData) : base(noteOn) {
		data = noteData;
	}

	/*
	 * Get the note content.
	 *
	 * @return the note content.
	 */
	public virtual ObjectId GetData() {
		return data;
	}

	internal virtual void SetData(ObjectId newData) {
		data = newData;
	}

	public override string ToString() {
		return "Note[" + Name() + " -> " + data.Name() + "]";
	}
}
