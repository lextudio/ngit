/*
 * Copyright (C) 2008, 2009 Google Inc.
 * Copyright (C) 2008, 2022 Shawn O. Pearce <spearce@spearce.org> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Treewalk;

using Sharpen;
using AndTreeFilter = NGit.Treewalk.Filter.AndTreeFilter;
using AnyObjectId = NGit.AnyObjectId;
using Attribute = NGit.Attributes.Attribute;
using AttributesHandler = NGit.Attributes.AttributesHandler;
using AttributesProvider = NGit.Attributes.AttributesProvider;
using Config = NGit.Config;
using ConfigConstants = NGit.ConfigConstants;
using Constants = NGit.Constants;
using CoreConfig = NGit.CoreConfig;
using CorruptObjectException = NGit.Errors.CorruptObjectException;
using DirCacheBuildIterator = NGit.Dircache.DirCacheBuildIterator;
using DirCacheIterator = NGit.Dircache.DirCacheIterator;
using EolStreamTypeUtil = NGit.Util.Io.EolStreamTypeUtil;
using FilterCommandRegistry = NGit.Attributes.FilterCommandRegistry;
using IncorrectObjectTypeException = NGit.Errors.IncorrectObjectTypeException;
using JGitInternalException = NGit.Api.Errors.JGitInternalException;
using MissingObjectException = NGit.Errors.MissingObjectException;
using MutableObjectId = NGit.MutableObjectId;
using ObjectId = NGit.ObjectId;
using OrTreeFilter = NGit.Treewalk.Filter.OrTreeFilter;
using PathFilter = NGit.Treewalk.Filter.PathFilter;
using QuotedString = NGit.Util.QuotedString;
using RawParseUtils = NGit.Util.RawParseUtils;
using Repository = NGit.Repository;
using RevTree = NGit.Revwalk.RevTree;
using StopWalkException = NGit.Errors.StopWalkException;
using TreeFilter = NGit.Treewalk.Filter.TreeFilter;

/// <summary>
/// Walks one or more <see cref="AbstractTreeIterator"/>s in
/// parallel.
/// </summary>
/// <remarks>
/// <para>
/// This class can perform n-way differences across as many trees as necessary.
/// </para><para>
/// Each tree added must have the same root as existing trees in the walk.
/// </para><para>
/// A TreeWalk instance can only be used once to generate results. Running a
/// second time requires creating a new TreeWalk instance, or invoking
/// <see cref="TreeWalk.Reset"/> and adding new trees before starting again. Resetting an
/// existing instance may be faster for some applications as some internal
/// buffers may be recycled.
/// </para><para>
/// TreeWalk instances are not thread-safe. Applications must either restrict
/// usage of a TreeWalk instance to a single thread, or implement their own
/// synchronization at a higher level.
/// </para><para>
/// Multiple simultaneous TreeWalk instances per
/// <see cref="Repository"/> are permitted, even from concurrent
/// threads.</para>
/// </remarks>
public class TreeWalk : AutoCloseable, AttributesProvider {
	[Sharpen.JavaName("NO_TREES")] private static readonly AbstractTreeIterator[] NoTrees = new AbstractTreeIterator[] {  };

	/// <summary>Type of operation to retrieve git attributes for.</summary>
	public class OperationType : Sharpen.Enum {
		/// <summary>
		/// Represents a checkout operation (for example a checkout or reset
		/// operation).
		/// </summary>
		[Sharpen.JavaName("CHECKOUT_OP")] public static readonly OperationType CheckoutOp = (OperationType)new OperationType().Init("CHECKOUT_OP", 0);

		/// <summary>Represents a checkin operation (for example an add operation)</summary>
		[Sharpen.JavaName("CHECKIN_OP")] public static readonly OperationType CheckinOp = (OperationType)new OperationType().Init("CHECKIN_OP", 1);

		private static readonly OperationType[] values_ = { CheckoutOp, CheckinOp };

		public static OperationType[] Values() {
			return (OperationType[])values_.Clone();
		}

		public static OperationType ValueOf(string name) {
			return (OperationType)Sharpen.Enum.ValueOf(typeof(OperationType), name);
		}
	}

	/// <summary>Type of operation you want to retrieve the git attributes for.</summary>
	private TreeWalk.OperationType operationType = TreeWalk.OperationType.CheckoutOp;

	/// <summary>
	/// The filter command as defined in gitattributes. The keys are
	/// filterName+"."+filterCommandType. E.g. "lfs.clean"
	/// </summary>
	private Map<string, string> filterCommandsByNameDotType = new HashMap<string, string>();

	/// <summary>Set the operation type of this walk</summary>
	/// <param name="operationType">
	/// a <see cref="TreeWalk.OperationType"/>
	///            object.
	/// </param>
	public virtual void SetOperationType(TreeWalk.OperationType operationType) {
		this.operationType = operationType;
	}

	/// <summary>Open a tree walk and filter to exactly one path.</summary>
	/// <param name="reader">the reader the walker will obtain tree data from.</param>
	/// <param name="path">single path to advance the tree walk instance into.</param>
	/// <param name="trees">one or more trees to walk through, all with the same root.</param>
	/// <returns>
	/// a new tree walk configured for exactly this one path; null if no
	///         path was found in any of the trees.
	/// </returns>
	/// <exception cref="System.IO.IOException">reading a pack file or loose object failed.</exception>
	/// <exception cref="CorruptObjectException">
	/// an tree object could not be read as its data stream did not
	///             appear to be a tree, or could not be inflated.
	/// </exception>
	/// <exception cref="IncorrectObjectTypeException">an object we expected to be a tree was not a tree.</exception>
	/// <exception cref="MissingObjectException">a tree object was not found.</exception>
	/// <remarks>
	/// The returned tree walk is already positioned on the requested path, so
	/// the caller should not need to invoke <see cref="TreeWalk.Next"/> unless they are
	/// looking for a possible directory/file name conflict.
	/// </remarks>
	public static TreeWalk ForPath(global::NGit.ObjectReader reader, string path, params AnyObjectId[] trees) {
		return ForPath(null, reader, path, trees);
	}

	/// <summary>Open a tree walk and filter to exactly one path.</summary>
	/// <param name="repo">
	/// repository to read config data and
	///            <see cref="global::NGit.Attributes.AttributesNodeProvider"/>
	///            from.
	/// </param>
	/// <param name="reader">the reader the walker will obtain tree data from.</param>
	/// <param name="path">single path to advance the tree walk instance into.</param>
	/// <param name="trees">one or more trees to walk through, all with the same root.</param>
	/// <returns>
	/// a new tree walk configured for exactly this one path; null if no
	///         path was found in any of the trees.
	/// </returns>
	/// <exception cref="System.IO.IOException">reading a pack file or loose object failed.</exception>
	/// <exception cref="CorruptObjectException">
	/// an tree object could not be read as its data stream did not
	///             appear to be a tree, or could not be inflated.
	/// </exception>
	/// <exception cref="IncorrectObjectTypeException">an object we expected to be a tree was not a tree.</exception>
	/// <exception cref="MissingObjectException">a tree object was not found.</exception>
	/// <remarks>
	/// The returned tree walk is already positioned on the requested path, so
	/// the caller should not need to invoke <see cref="TreeWalk.Next"/> unless they are
	/// looking for a possible directory/file name conflict.
	/// </remarks>
	public static TreeWalk ForPath(Repository repo, global::NGit.ObjectReader reader, string path, params AnyObjectId[] trees) {
		TreeWalk tw = new TreeWalk(repo, reader);
		PathFilter f = PathFilter.Create(path);
		tw.Filter = f;
		tw.Reset(trees);
		tw.IsRecursive = false;
		while (tw.Next()) {
			if (f.IsDone(tw)) {
				return tw;
			}
			else if (tw.IsSubtree) {
				tw.EnterSubtree();
			}
		}
		return null;
	}

	/// <summary>Open a tree walk and filter to exactly one path.</summary>
	/// <param name="db">repository to read tree object data from.</param>
	/// <param name="path">single path to advance the tree walk instance into.</param>
	/// <param name="trees">one or more trees to walk through, all with the same root.</param>
	/// <returns>
	/// a new tree walk configured for exactly this one path; null if no
	///         path was found in any of the trees.
	/// </returns>
	/// <exception cref="System.IO.IOException">reading a pack file or loose object failed.</exception>
	/// <exception cref="CorruptObjectException">
	/// an tree object could not be read as its data stream did not
	///             appear to be a tree, or could not be inflated.
	/// </exception>
	/// <exception cref="IncorrectObjectTypeException">an object we expected to be a tree was not a tree.</exception>
	/// <exception cref="MissingObjectException">a tree object was not found.</exception>
	/// <remarks>
	/// The returned tree walk is already positioned on the requested path, so
	/// the caller should not need to invoke <see cref="TreeWalk.Next"/> unless they are
	/// looking for a possible directory/file name conflict.
	/// </remarks>
	public static TreeWalk ForPath(Repository db, string path, params AnyObjectId[] trees) {
		using (global::NGit.ObjectReader reader = db.NewObjectReader())
		{
			return ForPath(db, reader, path, trees);
		}
	}

	/// <summary>Open a tree walk and filter to exactly one path.</summary>
	/// <param name="db">repository to read tree object data from.</param>
	/// <param name="path">single path to advance the tree walk instance into.</param>
	/// <param name="tree">the single tree to walk through.</param>
	/// <returns>
	/// a new tree walk configured for exactly this one path; null if no
	///         path was found in any of the trees.
	/// </returns>
	/// <exception cref="System.IO.IOException">reading a pack file or loose object failed.</exception>
	/// <exception cref="CorruptObjectException">
	/// an tree object could not be read as its data stream did not
	///             appear to be a tree, or could not be inflated.
	/// </exception>
	/// <exception cref="IncorrectObjectTypeException">an object we expected to be a tree was not a tree.</exception>
	/// <exception cref="MissingObjectException">a tree object was not found.</exception>
	/// <remarks>
	/// The returned tree walk is already positioned on the requested path, so
	/// the caller should not need to invoke <see cref="TreeWalk.Next"/> unless they are
	/// looking for a possible directory/file name conflict.
	/// </remarks>
	public static TreeWalk ForPath(Repository db, string path, RevTree tree) {
		return ForPath(db, path, new ObjectId[] { tree });
	}

	private readonly global::NGit.ObjectReader reader;

	private readonly bool closeReader;

	private readonly MutableObjectId idBuffer = new MutableObjectId();

	private TreeFilter filter;

	internal AbstractTreeIterator[] trees;

	private bool recursive;

	private bool postOrderTraversal;

	internal int depth;

	private bool advance;

	private bool postChildren;

	private global::NGit.Attributes.AttributesNodeProvider attributesNodeProvider;

	internal AbstractTreeIterator currentHead;

	/// <summary>
	/// Cached attributes for the current entry; per tree. Index i+1 is for tree
	/// i; index 0 is for the deprecated legacy behavior.
	/// </summary>
	private global::NGit.Attributes.Attributes[] attrs;

	/// <summary>
	/// Cached attributes handler; per tree. Index i+1 is for tree i; index 0 is
	/// for the deprecated legacy behavior.
	/// </summary>
	private AttributesHandler[] attributesHandlers;

	/// <summary>Can be set to identify the tree to use for <see cref="TreeWalk.Attributes"/>.</summary>
	private int headIndex = -1;

	private Config config;

	private Set<string> filterCommands;

	/// <summary>Create a new tree walker for a given repository.</summary>
	/// <param name="repo">
	/// the repository the walker will obtain data from. An
	///            ObjectReader will be created by the walker, and will be closed
	///            when the walker is closed.
	/// </param>
	public TreeWalk(Repository repo) : this(repo, repo.NewObjectReader(), true) {
	}

	/// <summary>Create a new tree walker for a given repository.</summary>
	/// <param name="repo">
	/// the repository the walker will obtain data from. An
	///            ObjectReader will be created by the walker, and will be closed
	///            when the walker is closed.
	/// </param>
	/// <param name="or">
	/// the reader the walker will obtain tree data from. The reader
	///            is not closed when the walker is closed.
	/// </param>
	public TreeWalk(Repository repo, global::NGit.ObjectReader or) : this(repo, or, false) {
	}

	/// <summary>Create a new tree walker for a given repository.</summary>
	/// <param name="or">
	/// the reader the walker will obtain tree data from. The reader
	///            is not closed when the walker is closed.
	/// </param>
	public TreeWalk(global::NGit.ObjectReader or) : this(null, or, false) {
	}

	private TreeWalk(Repository repo, global::NGit.ObjectReader or, bool closeReader) {
		if (repo != null) {
			config = repo.GetConfig();
			attributesNodeProvider = repo.CreateAttributesNodeProvider();
			filterCommands = FilterCommandRegistry.GetRegisteredFilterCommands();
		}
		else {
			config = null;
			attributesNodeProvider = null;
		}
		reader = or;
		filter = TreeFilter.All;
		trees = NoTrees;
		this.closeReader = closeReader;
	}

	/// <summary>Get the reader this walker is using to load objects.</summary>
	/// <value>the reader this walker is using to load objects.</value>
	public virtual global::NGit.ObjectReader ObjectReader => reader;

	/// <summary>Get the operation type</summary>
	/// <returns>the <see cref="TreeWalk.OperationType"/></returns>
	public virtual TreeWalk.OperationType GetOperationType() {
		return operationType;
	}

	/// <summary>Release any resources used by this walker's reader.</summary>
	/// <remarks>
	/// A walker that has been released can be used again, but may need to be
	/// released after the subsequent usage.
	/// </remarks>
	public virtual void Close() {
		if (closeReader) {
			reader.Close();
		}
	}

	/// <summary>Get the currently configured filter.</summary>
	/// <value>the current filter. Never null as a filter is always needed.</value>
	public virtual TreeFilter Filter {
		get {
			return filter;
		}
		set {
			filter = value != null ? value : TreeFilter.All;
		}
	}

	/// <summary>Is this walker automatically entering into subtrees?</summary>
	/// <value>true if automatically entering subtrees is enabled.</value>
	/// <remarks>
	/// If the walker is recursive then the caller will not see a subtree node
	/// and instead will only receive file nodes in all relevant subtrees.
	/// </remarks>
	public virtual bool IsRecursive {
		get {
			return recursive;
		}
		set {
			recursive = value;
		}
	}

	/// <summary>Does this walker return a tree entry after it exits the subtree?</summary>
	/// <value>true if subtrees are returned after entries within the subtree.</value>
	/// <remarks>
	/// <para>
	/// If post order traversal is enabled then the walker will return a subtree
	/// after it has returned the last entry within that subtree. This may cause
	/// a subtree to be seen by the application twice if <see cref="TreeWalk.IsRecursive"/>
	/// is false, as the application will see it once, call
	/// <see cref="TreeWalk.EnterSubtree"/>, and then see it again as it leaves the subtree.
	/// </para><para>
	/// If an application does not enable <see cref="TreeWalk.IsRecursive"/> and it does not
	/// call <see cref="TreeWalk.EnterSubtree"/> then the tree is returned only once as none
	/// of the children were processed.</para>
	/// </remarks>
	public virtual bool IsPostOrderTraversal {
		get {
			return postOrderTraversal;
		}
		set {
			postOrderTraversal = value;
		}
	}

	/// <summary>Get the attributes node provider</summary>
	/// <value>
	/// the <see cref="global::NGit.Attributes.AttributesNodeProvider"/>
	///         for this <see cref="TreeWalk"/>.
	/// </value>
	public virtual global::NGit.Attributes.AttributesNodeProvider AttributesNodeProvider {
		get {
			return attributesNodeProvider;
		}
		set {
			attributesNodeProvider = value;
		}
	}

	/// <summary>
	/// Identifies the tree at the given index as the head tree. This is the tree
	/// use by default to determine attributes and EOL modes.
	/// </summary>
	/// <param name="index">of the tree to use as head</param>
	/// <exception cref="System.ArgumentException">if the index is out of range</exception>
	public virtual void SetHead(int index) {
		if (index < 0 || index >= trees.Length) {
			throw new System.ArgumentException("Head index " + index + " out of range [0," + trees.Length + ')');
			//$NON-NLS-1$
		}
		headIndex = index;
	}

	/// <summary>Retrieve the git attributes for the current entry.</summary>
	/// <remarks>
	/// Git attribute computation
	///
	/// <list type="bullet">
	/// <item><description>Get the attributes matching the current path entry from the info file
	/// (see <see cref="global::NGit.Attributes.AttributesNodeProvider.InfoAttributesNode"/>).</description></item>
	/// <item><description>Completes the list of attributes using the .gitattributes files
	/// located on the current path (the further the directory that contains
	/// .gitattributes is from the path in question, the lower its precedence).
	/// For a checkin operation, it will look first on the working tree (if any).
	/// If there is no attributes file, it will fallback on the index. For a
	/// checkout operation, it will first use the index entry and then fallback
	/// on the working tree if none.</description></item>
	/// <item><description>In the end, completes the list of matching attributes using the
	/// global attribute file define in the configuration (see
	/// <see cref="global::NGit.Attributes.AttributesNodeProvider.GlobalAttributesNode"/>)</description></item>
	/// </list>
	///
	/// Iterator constraints
	///
	/// <para>
	/// In order to have a correct list of attributes for the current entry, this
	/// <see cref="TreeWalk"/> requires to have at least one
	/// <see cref="global::NGit.Attributes.AttributesNodeProvider"/> and a <see cref="DirCacheIterator"/> set up. An
	/// <see cref="global::NGit.Attributes.AttributesNodeProvider"/> is used to retrieve the attributes from
	/// the info attributes file and the global attributes file. The
	/// <see cref="DirCacheIterator"/> is used to retrieve the .gitattributes files
	/// stored in the index. A <see cref="WorkingTreeIterator"/> can also be provided
	/// to access the local version of the .gitattributes files. If none is
	/// provided it will fallback on the <see cref="DirCacheIterator"/>.
	/// </para>
	/// </remarks>
	public virtual global::NGit.Attributes.Attributes Attributes => GetAttributes(headIndex);

	/// <summary>Retrieves the git attributes based on the given tree.</summary>
	/// <param name="index">of the tree to use as base for the attributes</param>
	/// <returns>the attributes</returns>
	public virtual global::NGit.Attributes.Attributes GetAttributes(int index) {
		int attrIndex = index + 1;
		global::NGit.Attributes.Attributes result = attrs[attrIndex];
		if (result != null) {
			return result;
		}
		if (attributesNodeProvider == null) {
			throw new System.InvalidOperationException("The tree walk should have one AttributesNodeProvider set in order to compute the git attributes.");
			//$NON-NLS-1$
		}
		try {
			AttributesHandler handler = attributesHandlers[attrIndex];
			if (handler == null) {
				if (index < 0) {
					// Legacy behavior (headIndex not set, getAttributes() above
					// called)
					handler = new AttributesHandler(this, new SupplierLambda<CanonicalTreeParser>(() => {
						return GetTree<CanonicalTreeParser>(typeof(CanonicalTreeParser));
					}));
				}
				else {
					handler = new AttributesHandler(this, new SupplierLambda<CanonicalTreeParser>(() => {
						AbstractTreeIterator tree = trees[index];
						if (tree is CanonicalTreeParser) {
							return (CanonicalTreeParser)tree;
						}
						return null;
					}));
				}
				attributesHandlers[attrIndex] = handler;
			}
			result = handler.Attributes;
			attrs[attrIndex] = result;
			return result;
		}
		catch (System.IO.IOException e) {
			throw new JGitInternalException("Error while parsing attributes", e);
		}
	}

	/// <summary>
	/// Get the EOL stream type of the current entry using the config and
	/// <see cref="TreeWalk.Attributes"/>.
	/// </summary>
	/// <param name="opType">the operationtype (checkin/checkout) which should be used</param>
	/// <returns>
	/// the EOL stream type of the current entry using the config and
	///         <see cref="TreeWalk.Attributes"/>. Note that this method may return null
	///         if the <see cref="TreeWalk"/> is not based on
	///         a working tree
	/// </returns>
	public virtual CoreConfig.EolStreamType GetEolStreamType(TreeWalk.OperationType opType) {
		if (attributesNodeProvider == null || config == null) {
			return null;
		}
		TreeWalk.OperationType op = opType != null ? opType : operationType;
		return EolStreamTypeUtil.DetectStreamType(op, config.Get<WorkingTreeOptions>(WorkingTreeOptions.Key), Attributes);
	}

	/// <summary>
	/// Get the EOL stream type of the current entry for checking out using the
	/// config and <see cref="TreeWalk.Attributes"/>.
	/// </summary>
	/// <param name="tree">index of the tree the check-out is to be from</param>
	/// <returns>
	/// the EOL stream type of the current entry using the config and
	///         <see cref="TreeWalk.Attributes"/>. Note that this method may return null
	///         if the <see cref="TreeWalk"/> is not based on
	///         a working tree
	/// </returns>
	public virtual CoreConfig.EolStreamType GetCheckoutEolStreamType(int tree) {
		if (attributesNodeProvider == null || config == null) {
			return null;
		}
		global::NGit.Attributes.Attributes attr = GetAttributes(tree);
		return EolStreamTypeUtil.DetectStreamType(TreeWalk.OperationType.CheckoutOp, config.Get<WorkingTreeOptions>(WorkingTreeOptions.Key), attr);
	}

	/// <summary>Reset this walker so new tree iterators can be added to it.</summary>
	public virtual void Reset() {
		attrs = null;
		attributesHandlers = null;
		headIndex = -1;
		trees = NoTrees;
		advance = false;
		depth = 0;
	}

	/// <summary>Reset this walker to run over a single existing tree.</summary>
	/// <param name="id">
	/// the tree we need to parse. The walker will execute over this
	///            single tree if the reset is successful.
	/// </param>
	/// <exception cref="MissingObjectException">the given tree object does not exist in this repository.</exception>
	/// <exception cref="IncorrectObjectTypeException">
	/// the given object id does not denote a tree, but instead names
	///             some other non-tree type of object. Note that commits are not
	///             trees, even if they are sometimes called a "tree-ish".
	/// </exception>
	/// <exception cref="CorruptObjectException">
	/// the object claimed to be a tree, but its contents did not
	///             appear to be a tree. The repository may have data corruption.
	/// </exception>
	/// <exception cref="System.IO.IOException">a loose object or pack file could not be read.</exception>
	public virtual void Reset(AnyObjectId id) {
		if (trees.Length == 1) {
			AbstractTreeIterator o = trees[0];
			while (o.parent != null) {
				o = o.parent;
			}
			if (o is CanonicalTreeParser) {
				o.matches = null;
				o.matchShift = 0;
				((CanonicalTreeParser)o).Reset(reader, id);
				trees[0] = o;
			}
			else {
				trees[0] = ParserFor(id);
			}
		}
		else {
			trees = new AbstractTreeIterator[] { ParserFor(id) };
		}
		advance = false;
		depth = 0;
		attrs = new global::NGit.Attributes.Attributes[2];
		attributesHandlers = new AttributesHandler[2];
		headIndex = -1;
	}

	/// <summary>Reset this walker to run over a set of existing trees.</summary>
	/// <param name="ids">
	/// the trees we need to parse. The walker will execute over this
	///            many parallel trees if the reset is successful.
	/// </param>
	/// <exception cref="MissingObjectException">the given tree object does not exist in this repository.</exception>
	/// <exception cref="IncorrectObjectTypeException">
	/// the given object id does not denote a tree, but instead names
	///             some other non-tree type of object. Note that commits are not
	///             trees, even if they are sometimes called a "tree-ish".
	/// </exception>
	/// <exception cref="CorruptObjectException">
	/// the object claimed to be a tree, but its contents did not
	///             appear to be a tree. The repository may have data corruption.
	/// </exception>
	/// <exception cref="System.IO.IOException">a loose object or pack file could not be read.</exception>
	public virtual void Reset(params AnyObjectId[] ids) {
		int oldLen = trees.Length;
		int newLen = ids.Length;
		AbstractTreeIterator[] r = newLen == oldLen ? trees : new AbstractTreeIterator[newLen];
		for (int i = 0; i < newLen; i++) {
			AbstractTreeIterator o;
			if (i < oldLen) {
				o = trees[i];
				while (o.parent != null) {
					o = o.parent;
				}
				if (o is CanonicalTreeParser && o.pathOffset == 0) {
					o.matches = null;
					o.matchShift = 0;
					((CanonicalTreeParser)o).Reset(reader, ids[i]);
					r[i] = o;
					continue;
				}
			}
			o = ParserFor(ids[i]);
			r[i] = o;
		}
		trees = r;
		advance = false;
		depth = 0;
		if (oldLen == newLen) {
			Arrays.Fill(attrs, default);
			Arrays.Fill(attributesHandlers, default);
		}
		else {
			attrs = new global::NGit.Attributes.Attributes[newLen + 1];
			attributesHandlers = new AttributesHandler[newLen + 1];
		}
		headIndex = -1;
	}

	/// <summary>Add an already existing tree object for walking.</summary>
	/// <param name="id">identity of the tree object the caller wants walked.</param>
	/// <returns>position of this tree within the walker.</returns>
	/// <exception cref="MissingObjectException">the given tree object does not exist in this repository.</exception>
	/// <exception cref="IncorrectObjectTypeException">
	/// the given object id does not denote a tree, but instead names
	///             some other non-tree type of object. Note that commits are not
	///             trees, even if they are sometimes called a "tree-ish".
	/// </exception>
	/// <exception cref="CorruptObjectException">
	/// the object claimed to be a tree, but its contents did not
	///             appear to be a tree. The repository may have data corruption.
	/// </exception>
	/// <exception cref="System.IO.IOException">a loose object or pack file could not be read.</exception>
	/// <remarks>
	/// <para>
	/// The position of this tree is returned to the caller, in case the caller
	/// has lost track of the order they added the trees into the walker.
	/// </para><para>
	/// The tree must have the same root as existing trees in the walk.</para>
	/// </remarks>
	public virtual int AddTree(AnyObjectId id) {
		return AddTree(ParserFor(id));
	}

	/// <summary>Add an already created tree iterator for walking.</summary>
	/// <param name="p">
	/// an iterator to walk over. The iterator should be new, with no
	///            parent, and should still be positioned before the first entry.
	///            The tree which the iterator operates on must have the same
	///            root as other trees in the walk.
	/// </param>
	/// <returns>position of this tree within the walker.</returns>
	/// <remarks>
	/// <para>
	/// The position of this tree is returned to the caller, in case the caller
	/// has lost track of the order they added the trees into the walker.
	/// </para><para>
	/// The tree which the iterator operates on must have the same root as
	/// existing trees in the walk.</para>
	/// </remarks>
	public virtual int AddTree(AbstractTreeIterator p) {
		int n = trees.Length;
		AbstractTreeIterator[] newTrees = new AbstractTreeIterator[n + 1];
		JavaSystem.Arraycopy(trees, 0, newTrees, 0, n);
		newTrees[n] = p;
		p.matches = null;
		p.matchShift = 0;
		trees = newTrees;
		if (attrs == null) {
			attrs = new global::NGit.Attributes.Attributes[n + 2];
		}
		else {
			attrs = Arrays.CopyOf<global::NGit.Attributes.Attributes>(attrs, n + 2);
		}
		if (attributesHandlers == null) {
			attributesHandlers = new AttributesHandler[n + 2];
		}
		else {
			attributesHandlers = Arrays.CopyOf<AttributesHandler>(attributesHandlers, n + 2);
		}
		return n;
	}

	/// <summary>Get the number of trees known to this walker.</summary>
	/// <value>the total number of trees this walker is iterating over.</value>
	public virtual int TreeCount => trees.Length;

	/// <summary>Advance this walker to the next relevant entry.</summary>
	/// <returns>
	/// true if there is an entry available; false if all entries have
	///         been walked and the walk of this set of tree iterators is over.
	/// </returns>
	/// <exception cref="MissingObjectException">
	/// <see cref="TreeWalk.IsRecursive"/> was enabled, a subtree was found, but
	///             the subtree object does not exist in this repository. The
	///             repository may be missing objects.
	/// </exception>
	/// <exception cref="IncorrectObjectTypeException">
	/// <see cref="TreeWalk.IsRecursive"/> was enabled, a subtree was found, and
	///             the subtree id does not denote a tree, but instead names some
	///             other non-tree type of object. The repository may have data
	///             corruption.
	/// </exception>
	/// <exception cref="CorruptObjectException">
	/// the contents of a tree did not appear to be a tree. The
	///             repository may have data corruption.
	/// </exception>
	/// <exception cref="System.IO.IOException">a loose object or pack file could not be read.</exception>
	public virtual bool Next() {
		try {
			if (advance) {
				advance = false;
				postChildren = false;
				PopEntriesEqual();
			}
			for (; ; ) {
				Arrays.Fill(attrs, default);
				AbstractTreeIterator t = Min();
				if (t.Eof()) {
					if (depth > 0) {
						ExitSubtree();
						if (postOrderTraversal) {
							advance = true;
							postChildren = true;
							return true;
						}
						PopEntriesEqual();
						continue;
					}
					return false;
				}
				currentHead = t;
				if (filter.MatchFilter(this) == 1) {
					SkipEntriesEqual();
					continue;
				}
				if (recursive && global::NGit.FileMode.Tree.Equals(t.mode)) {
					EnterSubtree();
					continue;
				}
				advance = true;
				return true;
			}
		}
		catch (StopWalkException stop) {
			StopWalk();
			return false;
		}
	}

	/// <summary>Notify iterators the walk is aborting.</summary>
	/// <exception cref="System.IO.IOException">
	/// if traversal of remaining entries throws an exception during
	///             object access. This should never occur as remaining trees
	///             should already be in memory, however the methods used to
	///             finish traversal are declared to throw IOException.
	/// </exception>
	/// <remarks>
	/// Primarily to notify <see cref="DirCacheBuildIterator"/> the walk is aborting so
	/// that it can copy any remaining entries.
	/// </remarks>
	internal virtual void StopWalk() {
		foreach (AbstractTreeIterator t in trees) {
			t.StopWalk();
		}
	}

	/// <summary>Obtain the tree iterator for the current entry.</summary>
	/// <typeparam name="T">Type of returned <c>AbstractTreeIterator</c></typeparam>
	/// <param name="nth">tree to obtain the current iterator of.</param>
	/// <param name="clazz">type of the tree iterator expected by the caller.</param>
	/// <returns>
	/// r the current iterator of the requested type; null if the tree
	///         has no entry to match the current path.
	/// </returns>
	/// <remarks>
	/// Entering into (or exiting out of) a subtree causes the current tree
	/// iterator instance to be changed for the nth tree. This allows the tree
	/// iterators to manage only one list of items, with the diving handled by
	/// recursive trees.
	/// </remarks>
	public virtual T GetTree<T>(int nth, System.Type clazz) where T : AbstractTreeIterator {
		AbstractTreeIterator t = trees[nth];
		return t.matches == currentHead ? (T)(object)t : default;
	}

	/// <summary>
	/// Obtain the raw <see cref="global::NGit.FileMode"/> bits for the current
	/// entry.
	/// </summary>
	/// <param name="nth">tree to obtain the mode bits from.</param>
	/// <returns>mode bits for the current entry of the nth tree.</returns>
	/// <seealso cref="global::NGit.FileMode.FromBits"/>
	/// <remarks>
	/// Every added tree supplies mode bits, even if the tree does not contain
	/// the current entry. In the latter case
	/// <see cref="global::NGit.FileMode.Missing"/>'s mode bits (0) are
	/// returned.
	/// </remarks>
	public virtual int GetRawMode(int nth) {
		AbstractTreeIterator t = trees[nth];
		return t.matches == currentHead ? t.mode : 0;
	}

	/// <summary>Obtain the <see cref="global::NGit.FileMode"/> for the current entry.</summary>
	/// <param name="nth">tree to obtain the mode from.</param>
	/// <returns>mode for the current entry of the nth tree.</returns>
	/// <remarks>
	/// Every added tree supplies a mode, even if the tree does not contain the
	/// current entry. In the latter case
	/// <see cref="global::NGit.FileMode.Missing"/> is returned.
	/// </remarks>
	public virtual global::NGit.FileMode GetFileMode(int nth) {
		return global::NGit.FileMode.FromBits(GetRawMode(nth));
	}

	/// <summary>
	/// Obtain the <see cref="global::NGit.FileMode"/> for the current entry on
	/// the currentHead tree
	/// </summary>
	/// <value>mode for the current entry of the currentHead tree.</value>
	public virtual global::NGit.FileMode FileMode => global::NGit.FileMode.FromBits(currentHead.mode);

	/// <summary>Obtain the ObjectId for the current entry.</summary>
	/// <param name="nth">tree to obtain the object identifier from.</param>
	/// <returns>object identifier for the current tree entry.</returns>
	/// <seealso cref="TreeWalk.GetObjectId"/>
	/// <seealso cref="TreeWalk.IdEqual"/>
	/// <seealso cref="TreeWalk.GetObjectId"/>
	/// <seealso cref="TreeWalk.IdEqual"/>
	/// <remarks>
	/// <para>
	/// Using this method to compare ObjectId values between trees of this walker
	/// is very inefficient. Applications should try to use
	/// <see cref="TreeWalk.IdEqual"/> or <see cref="TreeWalk.GetObjectId"/>
	/// whenever possible.
	/// </para><para>
	/// Every tree supplies an object id, even if the tree does not contain the
	/// current entry. In the latter case
	/// <see cref="ObjectId.ZeroId"/> is returned.</para>
	/// </remarks>
	public virtual ObjectId GetObjectId(int nth) {
		AbstractTreeIterator t = trees[nth];
		return t.matches == currentHead ? t.GetEntryObjectId() : ObjectId.ZeroId();
	}

	/// <summary>Obtain the ObjectId for the current entry.</summary>
	/// <param name="out">buffer to copy the object id into.</param>
	/// <param name="nth">tree to obtain the object identifier from.</param>
	/// <seealso cref="TreeWalk.IdEqual"/>
	/// <remarks>
	/// <para>
	/// Every tree supplies an object id, even if the tree does not contain the
	/// current entry. In the latter case
	/// <see cref="ObjectId.ZeroId"/> is supplied.
	/// </para><para>
	/// Applications should try to use <see cref="TreeWalk.IdEqual"/> when possible
	/// as it avoids conversion overheads.</para>
	/// </remarks>
	public virtual void GetObjectId(MutableObjectId @out, int nth) {
		AbstractTreeIterator t = trees[nth];
		if (t.matches == currentHead) {
			t.GetEntryObjectId(@out);
		}
		else {
			@out.Clear();
		}
	}

	/// <summary>Compare two tree's current ObjectId values for equality.</summary>
	/// <param name="nthA">first tree to compare the object id from.</param>
	/// <param name="nthB">second tree to compare the object id from.</param>
	/// <returns>
	/// result of
	///         <c>getObjectId(nthA).equals(getObjectId(nthB))</c>.
	/// </returns>
	/// <seealso cref="TreeWalk.GetObjectId"/>
	public virtual bool IdEqual(int nthA, int nthB) {
		AbstractTreeIterator ch = currentHead;
		AbstractTreeIterator a = trees[nthA];
		AbstractTreeIterator b = trees[nthB];
		if (a.matches != ch && b.matches != ch) {
			// If neither tree matches the current path node then neither
			// tree has this entry. In such case the ObjectId is zero(),
			// and zero() is always equal to zero().
			//
			return true;
		}
		if (!a.HasId() || !b.HasId()) {
			return false;
		}
		if (a.matches == ch && b.matches == ch) {
			return a.IdEqual(b);
		}
		return false;
	}

	/// <summary>Get the current entry's name within its parent tree.</summary>
	/// <value>
	/// name of the current entry within the parent tree (or directory).
	///         The name never includes a '/'.
	/// </value>
	/// <remarks>
	/// This method is not very efficient and is primarily meant for debugging
	/// and final output generation. Applications should try to avoid calling it,
	/// and if invoked do so only once per interesting entry, where the name is
	/// absolutely required for correct function.
	/// </remarks>
	public virtual string NameString {
		get {
			AbstractTreeIterator t = currentHead;
			int off = t.pathOffset;
			int end = t.pathLen;
			return RawParseUtils.Decode(StandardCharsets.UTF_8, t.path, off, end);
		}
	}

	/// <summary>Get the current entry's complete path.</summary>
	/// <value>
	/// complete path of the current entry, from the root of the
	///         repository. If the current entry is in a subtree there will be at
	///         least one '/' in the returned string.
	/// </value>
	/// <remarks>
	/// This method is not very efficient and is primarily meant for debugging
	/// and final output generation. Applications should try to avoid calling it,
	/// and if invoked do so only once per interesting entry, where the name is
	/// absolutely required for correct function.
	/// </remarks>
	public virtual string PathString => PathOf(currentHead);

	/// <summary>Get the current entry's complete path as a UTF-8 byte array.</summary>
	/// <value>
	/// complete path of the current entry, from the root of the
	///         repository. If the current entry is in a subtree there will be at
	///         least one '/' in the returned string.
	/// </value>
	public virtual byte[] RawPath {
		get {
			AbstractTreeIterator t = currentHead;
			int n = t.pathLen;
			byte[] r = new byte[n];
			JavaSystem.Arraycopy(t.path, 0, r, 0, n);
			return r;
		}
	}

	/// <summary>Get the path length of the current entry.</summary>
	/// <value>The path length of the current entry.</value>
	public virtual int PathLength => currentHead.pathLen;

	/// <summary>Test if the supplied path matches the current entry's path.</summary>
	/// <param name="p">
	/// path buffer to test. Callers should ensure the path does not
	///            end with '/' prior to invocation.
	/// </param>
	/// <param name="pLen">number of bytes from <c>buf</c> to test.</param>
	/// <returns>
	/// -1 if the current path is a parent to p; 0 if p matches the current
	///         path; 1 if the current path is different and will never match
	///         again on this tree walk.
	/// </returns>
	/// <remarks>
	/// <para>
	/// This method detects if the supplied path is equal to, a subtree of, or
	/// not similar at all to the current entry. It is faster to use this
	/// method than to use <see cref="TreeWalk.PathString"/> to first create a String
	/// object, then test <c>startsWith</c> or some other type of string
	/// match function.
	/// </para><para>
	/// If the current entry is a subtree, then all paths within the subtree
	/// are considered to match it.</para>
	/// </remarks>
	public virtual int IsPathMatch(byte[] p, int pLen) {
		AbstractTreeIterator t = currentHead;
		byte[] c = t.path;
		int cLen = t.pathLen;
		int ci;
		for (ci = 0; ci < cLen && ci < pLen; ci++) {
			int c_value = (c[ci] & 0xff) - (p[ci] & 0xff);
			if (c_value != 0) {
				// Paths do not and will never match
				return 1;
			}
		}
		if (ci < cLen) {
			// Ran out of pattern but we still had current data.
			// If c[ci] == '/' then pattern matches the subtree.
			// Otherwise it is a partial match == miss
			return c[ci] == '/' ? 0 : 1;
		}
		if (ci < pLen) {
			// Ran out of current, but we still have pattern data.
			// If p[ci] == '/' then this subtree is a parent in the pattern,
			// otherwise it's a miss.
			return p[ci] == '/' && global::NGit.FileMode.Tree.Equals(t.mode) ? -1 : 1;
		}
		// Both strings are identical.
		return 0;
	}

	/// <summary>Test if the supplied path matches the current entry's path.</summary>
	/// <param name="p">
	/// path buffer to test. Callers should ensure the path does not
	///            end with '/' prior to invocation.
	/// </param>
	/// <param name="pLen">number of bytes from <c>buf</c> to test.</param>
	/// <returns>
	/// &lt; 0 if p is before the current path; 0 if p matches the current
	///         path; 1 if the current path is past p and p will never match
	///         again on this tree walk.
	/// </returns>
	/// <remarks>
	/// <para>
	/// This method tests that the supplied path is exactly equal to the current
	/// entry or is one of its parent directories. It is faster to use this
	/// method then to use <see cref="TreeWalk.PathString"/> to first create a String
	/// object, then test <c>startsWith</c> or some other type of string
	/// match function.
	/// </para><para>
	/// If the current entry is a subtree, then all paths within the subtree
	/// are considered to match it.</para>
	/// </remarks>
	public virtual int IsPathPrefix(byte[] p, int pLen) {
		AbstractTreeIterator t = currentHead;
		byte[] c = t.path;
		int cLen = t.pathLen;
		int ci;
		for (ci = 0; ci < cLen && ci < pLen; ci++) {
			int c_value = (c[ci] & 0xff) - (p[ci] & 0xff);
			if (c_value != 0) {
				return c_value;
			}
		}
		if (ci < cLen) {
			// Ran out of pattern but we still had current data.
			// If c[ci] == '/' then pattern matches the subtree.
			// Otherwise we cannot be certain so we return -1.
			//
			return c[ci] == '/' ? 0 : -1;
		}
		if (ci < pLen) {
			// Ran out of current, but we still have pattern data.
			// If p[ci] == '/' then pattern matches this subtree,
			// otherwise we cannot be certain so we return -1.
			//
			return p[ci] == '/' && global::NGit.FileMode.Tree.Equals(t.mode) ? 0 : -1;
		}
		// Both strings are identical.
		//
		return 0;
	}

	/// <summary>
	/// Test if the supplied path matches (being suffix of) the current entry's
	/// path.
	/// </summary>
	/// <param name="p">path buffer to test.</param>
	/// <param name="pLen">number of bytes from <c>buf</c> to test.</param>
	/// <returns>
	/// true if p is suffix of the current path;
	///         false if otherwise
	/// </returns>
	/// <remarks>
	/// This method tests that the supplied path is exactly equal to the current
	/// entry, or is relative to one of entry's parent directories. It is faster
	/// to use this method then to use <see cref="TreeWalk.PathString"/> to first create
	/// a String object, then test <c>endsWith</c> or some other type of
	/// string match function.
	/// </remarks>
	public virtual bool IsPathSuffix(byte[] p, int pLen) {
		AbstractTreeIterator t = currentHead;
		byte[] c = t.path;
		int cLen = t.pathLen;
		for (int i = 1; i <= pLen; i++) {
			// Pattern longer than current path
			if (i > cLen) {
				return false;
			}
			// Current path doesn't match pattern
			if (c[cLen - i] != p[pLen - i]) {
				return false;
			}
		}
		// Whole pattern tested -> matches
		return true;
	}

	/// <summary>Get the current subtree depth of this walker.</summary>
	/// <value>the current subtree depth of this walker.</value>
	public virtual int Depth => depth;

	/// <summary>Is the current entry a subtree?</summary>
	/// <value>true if <see cref="TreeWalk.EnterSubtree"/> will work on the current node.</value>
	/// <remarks>
	/// This method is faster then testing the raw mode bits of all trees to see
	/// if any of them are a subtree. If at least one is a subtree then this
	/// method will return true.
	/// </remarks>
	public virtual bool IsSubtree => global::NGit.FileMode.Tree.Equals(currentHead.mode);

	/// <summary>Is the current entry a subtree returned after its children?</summary>
	/// <value>
	/// true if the current node is a tree that has been returned after
	///         its children were already processed.
	/// </value>
	/// <seealso cref="TreeWalk.IsPostOrderTraversal"/>
	public virtual bool IsPostChildren => postChildren && IsSubtree;

	/// <summary>Enter into the current subtree.</summary>
	/// <exception cref="MissingObjectException">
	/// a subtree was found, but the subtree object does not exist in
	///             this repository. The repository may be missing objects.
	/// </exception>
	/// <exception cref="IncorrectObjectTypeException">
	/// a subtree was found, and the subtree id does not denote a
	///             tree, but instead names some other non-tree type of object.
	///             The repository may have data corruption.
	/// </exception>
	/// <exception cref="CorruptObjectException">
	/// the contents of a tree did not appear to be a tree. The
	///             repository may have data corruption.
	/// </exception>
	/// <exception cref="System.IO.IOException">a loose object or pack file could not be read.</exception>
	/// <remarks>
	/// If the current entry is a subtree this method arranges for its children
	/// to be returned before the next sibling following the subtree is returned.
	/// </remarks>
	public virtual void EnterSubtree() {
		Arrays.Fill(attrs, default);
		AbstractTreeIterator ch = currentHead;
		AbstractTreeIterator[] tmp = new AbstractTreeIterator[trees.Length];
		for (int i = 0; i < trees.Length; i++) {
			AbstractTreeIterator t = trees[i];
			AbstractTreeIterator n;
			// If we find a GITLINK when attempting to enter a subtree, then the
			// GITLINK must exist as a TREE in the index, meaning the working tree
			// entry should be treated as a TREE
			if (t.matches == ch && !t.Eof() && (global::NGit.FileMode.Tree.Equals(t.mode) || (global::NGit.FileMode.Gitlink.Equals(t.mode) && t.IsWorkTree))) {
				n = t.CreateSubtreeIterator(reader, idBuffer);
			}
			else {
				n = t.CreateEmptyTreeIterator();
			}
			tmp[i] = n;
		}
		depth++;
		advance = false;
		JavaSystem.Arraycopy(tmp, 0, trees, 0, trees.Length);
	}

	/// <summary>
	/// Returns an AbstractTreeIterator from <c>trees</c> with the smallest
	/// name, and sets its <c>matches</c> field. This may clobber
	/// <c>matches</c> in other <c>tree</c>s. Other iterators at the same name
	/// will have their <c>matches</c> pointing to the same <c>min()</c> value.
	/// </summary>
	/// <returns>the smallest tree iterator available.</returns>
	/// <exception cref="CorruptObjectException">if an object is corrupt</exception>
	internal virtual AbstractTreeIterator Min() {
		int i = 0;
		AbstractTreeIterator minRef = trees[i];
		while (minRef.Eof() && ++i < trees.Length) {
			minRef = trees[i];
		}
		if (minRef.Eof()) {
			return minRef;
		}
		minRef.matches = minRef;
		while (++i < trees.Length) {
			AbstractTreeIterator t = trees[i];
			if (t.Eof()) {
				continue;
			}
			int cmp = t.PathCompare(minRef);
			if (cmp < 0) {
				t.matches = t;
				minRef = t;
			}
			else if (cmp == 0) {
				t.matches = minRef;
			}
		}
		return minRef;
	}

	internal virtual void PopEntriesEqual() {
		AbstractTreeIterator ch = currentHead;
		foreach (AbstractTreeIterator t in trees) {
			if (t.matches == ch) {
				t.Next(1);
				t.matches = null;
			}
		}
	}

	internal virtual void SkipEntriesEqual() {
		AbstractTreeIterator ch = currentHead;
		foreach (AbstractTreeIterator t in trees) {
			if (t.matches == ch) {
				t.Skip();
				t.matches = null;
			}
		}
	}

	internal virtual void ExitSubtree() {
		depth--;
		for (int i = 0; i < trees.Length; i++) {
			trees[i] = trees[i].parent;
		}
		AbstractTreeIterator minRef = null;
		foreach (AbstractTreeIterator t in trees) {
			if (t.matches != t) {
				continue;
			}
			if (minRef == null || t.PathCompare(minRef) < 0) {
				minRef = t;
			}
		}
		currentHead = minRef;
	}

	private CanonicalTreeParser ParserFor(AnyObjectId id) {
		CanonicalTreeParser p = new CanonicalTreeParser();
		p.Reset(reader, id);
		return p;
	}

	internal static string PathOf(AbstractTreeIterator t) {
		return RawParseUtils.Decode(StandardCharsets.UTF_8, t.path, 0, t.pathLen);
	}

	internal static string PathOf(byte[] buf, int pos, int end) {
		return RawParseUtils.Decode(StandardCharsets.UTF_8, buf, pos, end);
	}

	/// <summary>Get the tree of that type.</summary>
	/// <param name="type">of the tree to be queried</param>
	/// <returns>the tree of that type or null if none is present.</returns>
	/// <typeparam name="T">a tree type.</typeparam>
	public virtual T GetTree<T>(System.Type type) where T : AbstractTreeIterator {
		foreach (AbstractTreeIterator tree in trees) {
			if (type.IsInstance(tree)) {
				return ((T)type.Cast(tree));
			}
		}
		return default;
	}

	/// <summary>
	/// Inspect config and attributes to return a filtercommand applicable for
	/// the current path.
	/// </summary>
	/// <param name="filterCommandType">
	/// which type of filterCommand should be executed. E.g. "clean",
	///            "smudge". For "smudge" consider using
	///            {<see cref="TreeWalk.GetSmudgeCommand"/> instead.
	/// @return a filter command
	/// @throws java.io.IOException
	///             if an IO error occurred
	/// @since 4.2
	/// </param>
	public virtual string GetFilterCommand(string filterCommandType) {
		global::NGit.Attributes.Attributes attributes = Attributes;
		Attribute f = attributes.Get(Constants.AttrFilter);
		if (f == null) {
			return null;
		}
		string filterValue = f.Value;
		if (filterValue == null) {
			return null;
		}
		string filterCommand = GetFilterCommandDefinition(filterValue, filterCommandType);
		if (filterCommand == null) {
			return null;
		}
		return filterCommand.ReplaceAll("%f", Matcher.QuoteReplacement(QuotedString.Bourne.Quote(PathString)));
	}

	/// <summary>
	/// Inspect config and attributes to return a filtercommand applicable for
	/// the current path.
	/// </summary>
	/// <param name="index">of the tree the item to be smudged is in</param>
	/// <returns>a filter command</returns>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	public virtual string GetSmudgeCommand(int index) {
		return GetSmudgeCommand(GetAttributes(index));
	}

	/// <summary>
	/// Inspect config and attributes to return a filtercommand applicable for
	/// the current path.
	/// </summary>
	/// <param name="attributes">to use</param>
	/// <returns>a filter command</returns>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	public virtual string GetSmudgeCommand(global::NGit.Attributes.Attributes attributes) {
		if (attributes == null) {
			return null;
		}
		Attribute f = attributes.Get(Constants.AttrFilter);
		if (f == null) {
			return null;
		}
		string filterValue = f.Value;
		if (filterValue == null) {
			return null;
		}
		string filterCommand = GetFilterCommandDefinition(filterValue, Constants.AttrFilterTypeSmudge);
		if (filterCommand == null) {
			return null;
		}
		return filterCommand.ReplaceAll("%f", Matcher.QuoteReplacement(QuotedString.Bourne.Quote(PathString)));
	}

	/// <summary>
	/// Get the filter command how it is defined in gitconfig. The returned
	/// string may contain "%f" which needs to be replaced by the current path
	/// before executing the filter command. These filter definitions are cached
	/// for better performance.
	/// </summary>
	/// <param name="filterDriverName">
	/// The name of the filter driver as it is referenced in the
	///            gitattributes file. E.g. "lfs". For each filter driver there
	///            may be many commands defined in the .gitconfig
	/// </param>
	/// <param name="filterCommandType">
	/// The type of the filter command for a specific filter driver.
	///            May be "clean" or "smudge".
	/// </param>
	/// <returns>
	/// the definition of the command to be executed for this filter
	///         driver and filter command
	/// </returns>
	private string GetFilterCommandDefinition(string filterDriverName, string filterCommandType) {
		if (config == null) {
			return null;
		}
		string key = filterDriverName + "." + filterCommandType;
		//$NON-NLS-1$
		string filterCommand = filterCommandsByNameDotType.Get(key);
		if (filterCommand != null) {
			return filterCommand;
		}
		if (config == null) {
			return null;
		}
		filterCommand = config.GetString(ConfigConstants.ConfigFilterSection, filterDriverName, filterCommandType);
		bool useBuiltin = config.GetBoolean(ConfigConstants.ConfigFilterSection, filterDriverName, ConfigConstants.ConfigKeyUsejgitbuiltin, false);
		if (useBuiltin) {
			string builtinFilterCommand = Constants.BuiltinFilterPrefix + filterDriverName + '/' + filterCommandType;
			if (filterCommands != null && filterCommands.Contains(builtinFilterCommand)) {
				filterCommand = builtinFilterCommand;
			}
		}
		if (filterCommand != null) {
			filterCommandsByNameDotType.Put(key, filterCommand);
		}
		return filterCommand;
	}
}
