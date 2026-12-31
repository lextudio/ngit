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
using ObjectInserter = NGit.ObjectInserter;
using ObjectReader = NGit.ObjectReader;

/// <summary>A tree that stores note objects.</summary>
/// <seealso cref="FanoutBucket"/>
/// <seealso cref="LeafBucket"/>
internal abstract class NoteBucket {
	internal abstract Note GetNote(AnyObjectId objId, ObjectReader reader);

	internal abstract global::Sharpen.Iterator<Note> Iterator(AnyObjectId objId, ObjectReader reader);

	internal abstract int EstimateSize(AnyObjectId noteOn, ObjectReader or);

	internal abstract InMemoryNoteBucket Set(AnyObjectId noteOn, AnyObjectId noteData, ObjectReader reader);

	internal abstract ObjectId WriteTree(ObjectInserter inserter);

	internal abstract ObjectId TreeId { get; }
}
