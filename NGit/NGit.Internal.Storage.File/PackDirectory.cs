/*
 * Copyright (C) 2009, Google Inc. and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Internal.Storage.File;

using Sharpen;
using AbbreviatedObjectId = NGit.AbbreviatedObjectId;
using AnyObjectId = NGit.AnyObjectId;
using Config = NGit.Config;
using ConfigConstants = NGit.ConfigConstants;
using Constants = NGit.Constants;
using CoreConfig = NGit.CoreConfig;
using CorruptObjectException = NGit.Errors.CorruptObjectException;
using FileUtils = NGit.Util.FileUtils;
using Iterators = NGit.Util.Iterators;
using JGitText = NGit.Internal.JGitText;
using ObjectId = NGit.ObjectId;
using ObjectLoader = NGit.ObjectLoader;
using ObjectToPack = NGit.Internal.Storage.Pack.ObjectToPack;
using PackExt = NGit.Internal.Storage.Pack.PackExt;
using PackInvalidException = NGit.Errors.PackInvalidException;
using PackMismatchException = NGit.Errors.PackMismatchException;
using PackWriter = NGit.Internal.Storage.Pack.PackWriter;
using SearchForReuseTimeout = NGit.Errors.SearchForReuseTimeout;

/// <summary>Traditional file system packed objects directory handler.</summary>
/// <remarks>
/// This is the <see cref="Pack"/>s object
/// representation for a Git object database, where objects are stored in
/// compressed containers known as
/// <see cref="Pack"/>s.
/// </remarks>
internal class PackDirectory {
	[Sharpen.JavaName("LOG")] private static readonly Logger Log = LoggerFactory.GetLogger(typeof(PackDirectory));

	[Sharpen.JavaName("MAX_PACKLIST_RESCAN_ATTEMPTS")] private const int MaxPacklistRescanAttempts = 5;

	[Sharpen.JavaName("NO_PACKS")] private static readonly PackDirectory.PackList NoPacks = new PackDirectory.PackList(FileSnapshot.Dirty, new Pack[0]);

	private readonly Config config;

	private readonly File directory;

	private readonly AtomicReference<PackDirectory.PackList> packList;

	private readonly CoreConfig.TrustStat trustPackStat;

	private readonly bool useMidx;

	/// <summary>Initialize a reference to an on-disk 'pack' directory.</summary>
	/// <param name="config">configuration this directory consults for write settings.</param>
	/// <param name="directory">the location of the <c>pack</c> directory.</param>
	internal PackDirectory(Config config, File directory) {
		this.config = config;
		this.directory = directory;
		packList = new AtomicReference<PackDirectory.PackList>(NoPacks);
		trustPackStat = config.Get<CoreConfig>(CoreConfig.Key).TrustPackStat;
		useMidx = config.GetBoolean(ConfigConstants.ConfigCoreSection, null, ConfigConstants.ConfigKeyMultipackindex, true);
	}

	/// <summary>Getter for the field <c>directory</c>.</summary>
	/// <value>the location of the <c>pack</c> directory.</value>
	internal virtual File Directory => directory;

	internal virtual void Create() {
		FileUtils.Mkdir(directory);
	}

	internal virtual void Close() {
		PackDirectory.PackList packs = packList.Get();
		if (packs != NoPacks && packList.CompareAndSet(packs, NoPacks)) {
			Pack.Close(Set.Of<Pack>(packs.packs));
		}
	}

	internal virtual Collection<Pack> Packs {
		get {
			PackDirectory.PackList list;
			do {
				list = packList.Get();
				if (list == NoPacks) {
					list = ScanPacks(list);
				}
			} while (SearchPacksAgain(list));
			return Collections.UnmodifiableCollection<Pack>(Arrays.AsList<Pack>(list.packs));
		}
	}

	public override string ToString() {
		return "PackDirectory[" + Directory + "]";
		//$NON-NLS-1$ //$NON-NLS-2$
	}

	/// <summary>Does the requested object exist in this PackDirectory?</summary>
	/// <param name="objectId">identity of the object to test for existence of.</param>
	/// <returns>
	/// <c>true</c> if the specified object is stored in this
	///         PackDirectory.
	/// </returns>
	internal virtual bool Has(AnyObjectId objectId) {
		return GetPack(objectId) != null;
	}

	/// <summary>
	/// Get the <see cref="Pack"/> for the
	/// specified object if it is stored in this PackDirectory.
	/// </summary>
	/// <param name="objectId">identity of the object to find the Pack for.</param>
	/// <returns>
	/// <see cref="Pack"/> which
	///         contains the specified object or <c>null</c> if it is not stored
	///         in this PackDirectory.
	/// </returns>
	internal virtual Pack GetPack(AnyObjectId objectId) {
		PackDirectory.PackList pList;
		do {
			pList = packList.Get();
			foreach (Pack p in pList.packs) {
				try {
					if (p.HasObject(objectId)) {
						return p;
					}
				}
				catch (System.IO.IOException e) {
					HandlePackError(e, p);
				}
			}
		} while (SearchPacksAgain(pList));
		return null;
	}

	/// <summary>Find objects matching the prefix abbreviation.</summary>
	/// <param name="matches">
	/// set to add any located ObjectIds to. This is an output
	///            parameter.
	/// </param>
	/// <param name="id">prefix to search for.</param>
	/// <param name="matchLimit">
	/// maximum number of results to return. At most this many
	///            ObjectIds should be added to matches before returning.
	/// </param>
	/// <returns>
	/// <c>true</c> if the matches were exhausted before reaching
	///         <c>maxLimit</c>.
	/// </returns>
	internal virtual bool Resolve(Set<ObjectId> matches, AbbreviatedObjectId id, int matchLimit) {
		// Go through the packs once. If we didn't find any resolutions
		// scan for new packs and check once more.
		int oldSize = matches.Size();
		PackDirectory.PackList pList;
		do {
			pList = packList.Get();
			foreach (Pack p in pList.packs) {
				try {
					p.Resolve(matches, id, matchLimit);
					p.ResetTransientErrorCount();
				}
				catch (System.IO.IOException e) {
					HandlePackError(e, p);
				}
				if (matches.Size() > matchLimit) {
					return false;
				}
			}
		} while (matches.Size() == oldSize && SearchPacksAgain(pList));
		return true;
	}

	internal virtual ObjectLoader Open(WindowCursor curs, AnyObjectId objectId) {
		PackDirectory.PackList pList;
		do {
			int retries = 0;
			for (; ; ) {
				pList = packList.Get();
				foreach (Pack p in pList.packs) {
					try {
						ObjectLoader ldr = p.Get(curs, objectId);
						p.ResetTransientErrorCount();
						if (ldr != null) {
							return ldr;
						}
					}
					catch (PackMismatchException e) {
						// Pack was modified; refresh the entire pack list.
						if (SearchPacksAgain(pList)) {
							retries = CheckRescanPackThreshold(retries, e);
							goto SEARCH_continue;
						}
					}
					catch (System.IO.IOException e) {
						HandlePackError(e, p);
					}
				}
				goto SEARCH_break;
				SEARCH_continue: ;
			}
			SEARCH_break: ;
		} while (SearchPacksAgain(pList));
		return null;
	}

	internal virtual long GetSize(WindowCursor curs, AnyObjectId id) {
		PackDirectory.PackList pList;
		do {
			int retries = 0;
			for (; ; ) {
				pList = packList.Get();
				foreach (Pack p in pList.packs) {
					try {
						long len = p.GetObjectSize(curs, id);
						p.ResetTransientErrorCount();
						if (0 <= len) {
							return len;
						}
					}
					catch (PackMismatchException e) {
						// Pack was modified; refresh the entire pack list.
						if (SearchPacksAgain(pList)) {
							retries = CheckRescanPackThreshold(retries, e);
							goto SEARCH_continue;
						}
					}
					catch (System.IO.IOException e) {
						HandlePackError(e, p);
					}
				}
				goto SEARCH_break;
				SEARCH_continue: ;
			}
			SEARCH_break: ;
		} while (SearchPacksAgain(pList));
		return -1;
	}

	internal virtual void SelectRepresentation(PackWriter packer, ObjectToPack otp, WindowCursor curs) {
		PackDirectory.PackList pList = packList.Get();
		int retries = 0;
		for (; ; ) {
			foreach (Pack p in pList.InReverse()) {
				try {
					LocalObjectRepresentation rep = p.Representation(curs, otp);
					p.ResetTransientErrorCount();
					if (rep != null) {
						if (!packer.Select(otp, rep)) {
							return;
						}
						packer.CheckSearchForReuseTimeout();
					}
				}
				catch (SearchForReuseTimeout e) {
					goto SEARCH_break;
				}
				catch (PackMismatchException e) {
					// Pack was modified; refresh the entire pack list.
					//
					retries = CheckRescanPackThreshold(retries, e);
					pList = ScanPacks(pList);
					goto SEARCH_continue;
				}
				catch (System.IO.IOException e) {
					HandlePackError(e, p);
				}
			}
			goto SEARCH_break;
			SEARCH_continue: ;
		}
		SEARCH_break: ;
	}

	private int CheckRescanPackThreshold(int retries, PackMismatchException e) {
		if (retries++ > MaxPacklistRescanAttempts) {
			e.IsPermanent = true;
			throw e;
		}
		return retries;
	}

	private void HandlePackError(System.IO.IOException e, Pack p) {
		System.Exception cause = e.GetCause();
		if (e is System.IO.FileNotFoundException || cause is System.IO.FileNotFoundException) {
			HandleFileNotFound(e, p);
		}
		else if (e is CorruptObjectException || e is PackInvalidException) {
			HandleCorruptPack(e, p);
		}
		else if (FileUtils.IsStaleFileHandleInCausalChain(e)) {
			HandleStaleFileHandle(e, p);
		}
		else {
			HandleTransientError(e, p, JGitText.Get().exceptionWhileReadingPack);
		}
	}

	private void HandleFileNotFound(System.IO.IOException e, Pack p) {
		if (p.PackFile.Exists()) {
			HandleTransientError(e, p, JGitText.Get().packInaccessible);
		}
		else {
			if (Log.IsDebugEnabled()) {
				Log.Debug(MessageFormat.Format(JGitText.Get().packWasDeleted, p.PackFile.GetAbsolutePath()), e);
			}
			Remove(p);
		}
	}

	private void HandleCorruptPack(System.IO.IOException e, Pack p) {
		Log.Warn(MessageFormat.Format(JGitText.Get().corruptPack, p.PackFile.GetAbsolutePath()), e);
		// Assume the pack is corrupted, and remove it from the list.
		Remove(p);
	}

	private void HandleStaleFileHandle(System.IO.IOException e, Pack p) {
		Log.Warn(MessageFormat.Format(JGitText.Get().packHandleIsStale, p.PackFile.GetAbsolutePath()), e);
		Remove(p);
	}

	private void HandleTransientError(System.IO.IOException e, Pack p, string errorTemplate) {
		int transientErrorCount = p.IncrementTransientErrorCount();
		if (DoLogExponentialBackoff(transientErrorCount)) {
			Log.Error(MessageFormat.Format(errorTemplate, p.PackFile.GetAbsolutePath(), Integer.ValueOf(transientErrorCount)), e);
		}
	}

	/// <param name="n">count of consecutive failures</param>
	/// <returns><c>true</c> if i is a power of 2</returns>
	private bool DoLogExponentialBackoff(int n) {
		return (n & (n - 1)) == 0;
	}

	internal virtual bool SearchPacksAgain(PackDirectory.PackList old) {
		switch (trustPackStat.Ordinal()) {
		case 0 /* NEVER */:
			break;
		case 2 /* AFTER_OPEN */:
			try {
				using (InputStream _ = Files.NewInputStream(directory.ToPath()))
				{
					// open the pack directory to refresh attributes (on some NFS
					// clients)
				}
			}
			catch (System.IO.IOException e) {
				// ignore
			}
			goto case 1 /* ALWAYS */;
		//$FALL-THROUGH$
		case 1 /* ALWAYS */:
			if (!old.snapshot.IsModified(directory)) {
				return false;
			}
			break;
		case 3 /* INHERIT */:
			break;
			// only used in CoreConfig internally
		}
		return old != ScanPacks(old);
	}

	internal virtual void Insert(Pack pack) {
		PackDirectory.PackList o;
		PackDirectory.PackList n;
		do {
			o = packList.Get();
			// If the pack in question is already present in the list
			// (picked up by a concurrent thread that did a scan?) we
			// do not want to insert it a second time.
			//
			Pack[] oldList = o.packs;
			string name = pack.PackFile.GetName();
			foreach (Pack p in oldList) {
				if (name.Equals(p.PackFile.GetName())) {
					return;
				}
			}
			Pack[] newList = new Pack[1 + oldList.Length];
			newList[0] = pack;
			JavaSystem.Arraycopy(oldList, 0, newList, 1, oldList.Length);
			n = new PackDirectory.PackList(o.snapshot, newList);
		} while (!packList.CompareAndSet(o, n));
	}

	private void Remove(Pack deadPack) {
		PackDirectory.PackList o;
		PackDirectory.PackList n;
		do {
			o = packList.Get();
			Pack[] oldList = o.packs;
			int j = IndexOf(oldList, deadPack);
			if (j < 0) {
				break;
			}
			Pack[] newList = new Pack[oldList.Length - 1];
			JavaSystem.Arraycopy(oldList, 0, newList, 0, j);
			JavaSystem.Arraycopy(oldList, j + 1, newList, j, newList.Length - j);
			n = new PackDirectory.PackList(o.snapshot, newList);
		} while (!packList.CompareAndSet(o, n));
		deadPack.Close();
	}

	private static int IndexOf(Pack[] list, Pack pack) {
		for (int i = 0; i < list.Length; i++) {
			if (list[i] == pack) {
				return i;
			}
		}
		return -1;
	}

	private PackDirectory.PackList ScanPacks(PackDirectory.PackList original) {
		lock (packList) {
			PackDirectory.PackList o;
			PackDirectory.PackList n;
			do {
				o = packList.Get();
				if (o != original) {
					// Another thread did the scan for us, while we
					// were blocked on the monitor above.
					//
					return o;
				}
				n = ScanPacksImpl(o);
				if (n == o) {
					return n;
				}
			} while (!packList.CompareAndSet(o, n));
			return n;
		}
	}

	private PackDirectory.PackList ScanPacksImpl(PackDirectory.PackList old) {
		Map<string, Pack> forReuse = ReuseMap(old);
		FileSnapshot snapshot = FileSnapshot.Save(directory);
		Map<string, Map<PackExt, PackFile>> packFilesByExtById = PackFilesByExtById;
		List<Pack> list = new ArrayList<Pack>(packFilesByExtById.Size());
		bool foundNew = false;
		foreach (Map<PackExt, PackFile> packFilesByExt in packFilesByExtById.Values()) {
			PackFile packFile = packFilesByExt.Get(PackExt.Pack);
			if (packFile == null || !packFilesByExt.ContainsKey(PackExt.Index)) {
				// Sometimes C Git's HTTP fetch transport leaves a
				// .idx file behind and does not download the .pack.
				// We have to skip over such useless indexes.
				// Also skip if we don't have any index for this id
				continue;
			}
			Pack oldPack = forReuse.Get(packFile.GetName());
			if (oldPack != null && !oldPack.FileSnapshot.IsModified(packFile)) {
				forReuse.Remove(packFile.GetName());
				list.Add(oldPack);
				PackFile bitMaps = packFilesByExt.Get(PackExt.BitmapIndex);
				if (bitMaps != null) {
					oldPack.SetBitmapIndexFile(bitMaps);
				}
				continue;
			}
			list.Add(new Pack(config, packFile, packFilesByExt.Get(PackExt.BitmapIndex)));
			foundNew = true;
		}
		PackMidx theMidx = null;
		File midx = new File(directory, Constants.MidxFile);
		if (useMidx && midx.Exists()) {
			Pack oldMidx = forReuse.Get(midx.GetName());
			if (oldMidx != null && !oldMidx.FileSnapshot.IsModified(midx)) {
				// Reuse the previous instance
				forReuse.Remove(midx.GetName());
				theMidx = (PackMidx)oldMidx;
			}
			else {
				try {
					theMidx = new PackMidx(config, midx, list);
					foundNew = true;
				}
				catch (System.IO.IOException e) {
					// pass
					Log.Warn(MessageFormat.Format(JGitText.Get().cannotOpenMidx, midx.GetAbsolutePath(), e.Message));
				}
			}
		}
		// If we did not discover any new files, the modification time was not
		// changed, and we did not remove any files, then the set of files is
		// the same as the set we were given. Instead of building a new object
		// return the same collection.
		//
		if (!foundNew && forReuse.IsEmpty() && snapshot.Equals(old.snapshot)) {
			old.snapshot.SetClean(snapshot);
			return old;
		}
		Pack.Close(new HashSet<Pack>(forReuse.Values()));
		if (list.IsEmpty()) {
			return new PackDirectory.PackList(snapshot, NoPacks.packs);
		}
		if (useMidx && theMidx != null) {
			// Replace the covered packs with the midx in the list
			Set<string> coveredPackNames = theMidx.CoveredPacks.Stream().Map<string>(new FunctionLambda<Pack, string>((p) => p.PackName)).Collect<Set<string>, object>(Collectors.ToUnmodifiableSet<string>());
			int packsBefore = list.Size();
			list = list.Stream().Filter(new PredicateLambda<Pack>((p) => !coveredPackNames.Contains(p.PackName))).Collect<ArrayList<Pack>, object>(Collectors.ToCollection<Pack, ArrayList<Pack>>(new SupplierLambda<ArrayList<Pack>>(() => new ArrayList<Pack>())));
			int packsAfter = list.Size();
			Log.Debug(Strings.Format("Mangling packlist: midx replaces %d packs (list went from %d to %d packs)", coveredPackNames.Size(), packsBefore, packsAfter));
			list.Add(theMidx);
		}
		Pack[] r = list.ToArray<Pack>(new Pack[0]);
		Arrays.Sort<Pack>(r, Pack.Sort);
		return new PackDirectory.PackList(snapshot, r);
	}

	private static Map<string, Pack> ReuseMap(PackDirectory.PackList old) {
		Map<string, Pack> forReuse = new HashMap<string, Pack>();
		Deque<Pack> queue = new ArrayDeque<Pack>(List.Of<Pack>(old.packs));
		while (!queue.IsEmpty()) {
			Pack p = queue.RemoveFirst();
			if (p.Invalid()) {
				// The pack instance is corrupted, and cannot be safely used
				// again. Do not include it in our reuse map.
				//
				p.Close();
				continue;
			}
			queue.AddAll(p.CoveredPacks);
			Pack prior = forReuse.Put(p.PackFile.GetName(), p);
			if (prior != null) {
				// This should never occur. It should be impossible for us
				// to have two pack files with the same name, as all of them
				// came out of the same directory. If it does, we promised to
				// close any PackFiles we did not reuse, so close the second,
				// readers are likely to be actively using the first.
				//
				forReuse.Put(prior.PackFile.GetName(), prior);
				p.Close();
			}
		}
		return forReuse;
	}

	/// <summary>
	/// Scans the pack directory for
	/// <see cref="PackFile"/>s and returns them
	/// organized by their extensions and their pack ids
	///
	/// Skips files in the directory that we cannot create a
	/// <see cref="PackFile"/> for.
	/// </summary>
	/// <value>
	/// a map of <see cref="PackFile"/>s
	///         and <see cref="PackExt"/>s keyed
	///         by pack ids
	/// </value>
	private Map<string, Map<PackExt, PackFile>> PackFilesByExtById {
		get {
			string[] nameList = directory.List();
			if (nameList == null) {
				return Collections.EmptyMap<string, Map<PackExt, PackFile>>();
			}
			Map<string, Map<PackExt, PackFile>> packFilesByExtById = new HashMap<string, Map<PackExt, PackFile>>(nameList.Length / 2);
			// assume roughly 2 files per id
			foreach (string name in nameList) {
				try {
					PackFile pack = new PackFile(directory, name);
					if (pack.PackExt != null && !pack.IsTmpGCFile) {
						Map<PackExt, PackFile> packByExt = packFilesByExtById.Get(pack.Id);
						if (packByExt == null) {
							packByExt = new EnumMap<PackExt, PackFile>(typeof(PackExt));
							packFilesByExtById.Put(pack.Id, packByExt);
						}
						packByExt.Put(pack.PackExt, pack);
					}
				}
				catch (System.ArgumentException e) {
					continue;
				}
			}
			return packFilesByExtById;
		}
	}

	internal sealed class PackList {
		/// <summary>State just before reading the pack directory.</summary>
		internal readonly FileSnapshot snapshot;

		/// <summary>All known packs, sorted by <see cref="Pack.Sort"/>.</summary>
		internal readonly Pack[] packs;

		internal PackList(FileSnapshot monitor, Pack[] packs) {
			this.snapshot = monitor;
			this.packs = packs;
		}

		internal Iterable<Pack> InReverse() {
			return Iterators.Iterable<Pack>(ReverseIterator());
		}

		internal Iterator<Pack> ReverseIterator() {
			return Iterators.ReverseIterator<Pack>(packs);
		}
	}
}
