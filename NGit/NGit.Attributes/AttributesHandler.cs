/*
 * Copyright (C) 2015, 2022 Ivan Motsch <ivan.motsch@bsiag.com> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Attributes;

using Sharpen;
using AbstractTreeIterator = NGit.Treewalk.AbstractTreeIterator;
using CanonicalTreeParser = NGit.Treewalk.CanonicalTreeParser;
using DirCacheIterator = NGit.Dircache.DirCacheIterator;
using FileMode = NGit.FileMode;
using TreeWalk = NGit.Treewalk.TreeWalk;
using WorkingTreeIterator = NGit.Treewalk.WorkingTreeIterator;

/*
 * The attributes handler knows how to retrieve, parse and merge attributes from
 * the various gitattributes files. Furthermore it collects and expands macro
 * expressions. The method {@link #getAttributes()} yields the ready processed
 * attributes for the current path represented by the
 * {@link org.eclipse.jgit.treewalk.TreeWalk}
 * <p>
 * The implementation is based on the specifications in
 * http://git-scm.com/docs/gitattributes
 *
 * @since 4.3
 */
public class AttributesHandler {
	private const string MACRO_PREFIX = "[attr]";

	//$NON-NLS-1$
	private const string BINARY_RULE_KEY = "binary";

	//$NON-NLS-1$
	/*
	 * This is the default <b>binary</b> rule that is present in any git folder
	 * <code>[attr]binary -diff -merge -text</code>
	 */
	private static readonly List<Attribute> BINARY_RULE_ATTRIBUTES = (new AttributesRule(MACRO_PREFIX + BINARY_RULE_KEY, "-diff -merge -text")).Attributes;

	private readonly TreeWalk treeWalk;

	private readonly Supplier<CanonicalTreeParser> attributesTree;

	private readonly global::NGit.Attributes.AttributesNode globalNode;

	private readonly global::NGit.Attributes.AttributesNode infoNode;

	private readonly Map<string, List<Attribute>> expansions = new HashMap<string, List<Attribute>>();

	/*
	 * Create an {@link org.eclipse.jgit.attributes.AttributesHandler} with
	 * default rules as well as merged rules from global, info and worktree root
	 * attributes
	 *
	 * @param treeWalk
	 *            a {@link org.eclipse.jgit.treewalk.TreeWalk}
	 * @throws java.io.IOException
	 *             if an IO error occurred
	 * @deprecated since 6.1, use {@link #AttributesHandler(TreeWalk, Supplier)}
	 *             instead
	 */
	public AttributesHandler(TreeWalk treeWalk) : this(treeWalk, new SupplierLambda<CanonicalTreeParser>(() => treeWalk.GetTree<CanonicalTreeParser>(typeof(CanonicalTreeParser)))) {
	}

	/*
	 * Create an {@link org.eclipse.jgit.attributes.AttributesHandler} with
	 * default rules as well as merged rules from global, info and worktree root
	 * attributes
	 *
	 * @param treeWalk
	 *            a {@link org.eclipse.jgit.treewalk.TreeWalk}
	 * @param attributesTree
	 *            the tree to read .gitattributes from
	 * @throws java.io.IOException
	 *             if an IO error occurred
	 * @since 6.1
	 */
	public AttributesHandler(TreeWalk treeWalk, Supplier<CanonicalTreeParser> attributesTree) {
		this.treeWalk = treeWalk;
		this.attributesTree = attributesTree;
		AttributesNodeProvider attributesNodeProvider = treeWalk.AttributesNodeProvider;
		this.globalNode = attributesNodeProvider != null ? attributesNodeProvider.GlobalAttributesNode : null;
		this.infoNode = attributesNodeProvider != null ? attributesNodeProvider.InfoAttributesNode : null;
		global::NGit.Attributes.AttributesNode rootNode = AttributesNode(treeWalk, RootOf<WorkingTreeIterator>(treeWalk.GetTree<WorkingTreeIterator>(typeof(WorkingTreeIterator))), RootOf<DirCacheIterator>(treeWalk.GetTree<DirCacheIterator>(typeof(DirCacheIterator))), RootOf<CanonicalTreeParser>(attributesTree.Get()));
		expansions.Put(BINARY_RULE_KEY, BINARY_RULE_ATTRIBUTES);
		foreach (global::NGit.Attributes.AttributesNode node in new global::NGit.Attributes.AttributesNode[] { globalNode, rootNode, infoNode }) {
			if (node == null) {
				continue;
			}
			foreach (AttributesRule rule in node.Rules) {
				if (rule.Pattern.StartsWithOrdinal(MACRO_PREFIX)) {
					expansions.Put(rule.Pattern.Substring(MACRO_PREFIX.Length).TrimAscii(), rule.Attributes);
				}
			}
		}
	}

	/*
	 * See {@link org.eclipse.jgit.treewalk.TreeWalk#getAttributes()}
	 *
	 * @return the {@link org.eclipse.jgit.attributes.Attributes} for the
	 *         current path represented by the
	 *         {@link org.eclipse.jgit.treewalk.TreeWalk}
	 * @throws java.io.IOException
	 *             if an IO error occurred
	 */
	public virtual global::NGit.Attributes.Attributes Attributes {
		get {
			string entryPath = treeWalk.PathString;
			bool isDirectory = (treeWalk.FileMode == FileMode.TREE);
			global::NGit.Attributes.Attributes attributes = new global::NGit.Attributes.Attributes();
			// Gets the info attributes
			MergeInfoAttributes(entryPath, isDirectory, attributes);
			// Gets the attributes located on the current entry path
			MergePerDirectoryEntryAttributes(entryPath, entryPath.LastIndexOfOrdinal('/'), isDirectory, treeWalk.GetTree<WorkingTreeIterator>(typeof(WorkingTreeIterator)), treeWalk.GetTree<DirCacheIterator>(typeof(DirCacheIterator)), attributesTree.Get(), attributes);
			// Gets the attributes located in the global attribute file
			MergeGlobalAttributes(entryPath, isDirectory, attributes);
			// now after all attributes are collected - in the correct hierarchy
			// order - remove all unspecified entries (the ! marker)
			foreach (Attribute a in attributes.All) {
				if (a.GetState() == Attribute.State.UNSPECIFIED) {
					attributes.Remove(a.Key);
				}
			}
			return attributes;
		}
	}

	/*
	 * Merges the matching GLOBAL attributes for an entry path.
	 *
	 * @param entryPath
	 *            the path to test. The path must be relative to this attribute
	 *            node's own repository path, and in repository path format
	 *            (uses '/' and not '\').
	 * @param isDirectory
	 *            true if the target item is a directory.
	 * @param result
	 *            that will hold the attributes matching this entry path. This
	 *            method will NOT override any existing entry in attributes.
	 */
	private void MergeGlobalAttributes(string entryPath, bool isDirectory, global::NGit.Attributes.Attributes result) {
		MergeAttributes(globalNode, entryPath, isDirectory, result);
	}

	/*
	 * Merges the matching INFO attributes for an entry path.
	 *
	 * @param entryPath
	 *            the path to test. The path must be relative to this attribute
	 *            node's own repository path, and in repository path format
	 *            (uses '/' and not '\').
	 * @param isDirectory
	 *            true if the target item is a directory.
	 * @param result
	 *            that will hold the attributes matching this entry path. This
	 *            method will NOT override any existing entry in attributes.
	 */
	private void MergeInfoAttributes(string entryPath, bool isDirectory, global::NGit.Attributes.Attributes result) {
		MergeAttributes(infoNode, entryPath, isDirectory, result);
	}

	/*
	 * Merges the matching working directory attributes for an entry path.
	 *
	 * @param entryPath
	 *            the path to test. The path must be relative to this attribute
	 *            node's own repository path, and in repository path format
	 *            (uses '/' and not '\').
	 * @param nameRoot
	 *            index of the '/' preceeding the current level, or -1 if none
	 * @param isDirectory
	 *            true if the target item is a directory.
	 * @param workingTreeIterator
	 *            the working tree iterator
	 * @param dirCacheIterator
	 *            the dircache iterator
	 * @param otherTree
	 *            another tree
	 * @param result
	 *            that will hold the attributes matching this entry path. This
	 *            method will NOT override any existing entry in attributes.
	 * @throws IOException
	 *             if an IO error occurred
	 */
	private void MergePerDirectoryEntryAttributes(string entryPath, int nameRoot, bool isDirectory, WorkingTreeIterator workingTreeIterator, DirCacheIterator dirCacheIterator, CanonicalTreeParser otherTree, global::NGit.Attributes.Attributes result) {
		// Prevents infinite recurrence
		if (workingTreeIterator != null || dirCacheIterator != null || otherTree != null) {
			global::NGit.Attributes.AttributesNode attributesNode = AttributesNode(treeWalk, workingTreeIterator, dirCacheIterator, otherTree);
			if (attributesNode != null) {
				MergeAttributes(attributesNode, entryPath.Substring(nameRoot + 1), isDirectory, result);
			}
			MergePerDirectoryEntryAttributes(entryPath, entryPath.LastIndexOfOrdinal('/', nameRoot - 1), isDirectory, ParentOf<WorkingTreeIterator>(workingTreeIterator), ParentOf<DirCacheIterator>(dirCacheIterator), ParentOf<CanonicalTreeParser>(otherTree), result);
		}
	}

	/*
	 * Merges the matching node attributes for an entry path.
	 *
	 * @param node
	 *            the node to scan for matches to entryPath
	 * @param entryPath
	 *            the path to test. The path must be relative to this attribute
	 *            node's own repository path, and in repository path format
	 *            (uses '/' and not '\').
	 * @param isDirectory
	 *            true if the target item is a directory.
	 * @param result
	 *            that will hold the attributes matching this entry path. This
	 *            method will NOT override any existing entry in attributes.
	 */
	protected internal virtual void MergeAttributes(global::NGit.Attributes.AttributesNode node, string entryPath, bool isDirectory, global::NGit.Attributes.Attributes result) {
		if (node == null) {
			return;
		}
		List<AttributesRule> rules = node.Rules;
		// Parse rules in the reverse order that they were read since the last
		// entry should be used
		ListIterator<AttributesRule> ruleIterator = rules.ListIterator(rules.Size());
		while (ruleIterator.HasPrevious()) {
			AttributesRule rule = ruleIterator.Previous();
			if (rule.IsMatch(entryPath, isDirectory)) {
				ListIterator<Attribute> attributeIte = rule.Attributes.ListIterator(rule.Attributes.Size());
				// Parses the attributes in the reverse order that they were
				// read since the last entry should be used
				while (attributeIte.HasPrevious()) {
					ExpandMacro(attributeIte.Previous(), result);
				}
			}
		}
	}

	/*
	 * Expand a macro
	 *
	 * @param attr
	 *            a {@link org.eclipse.jgit.attributes.Attribute}
	 * @param result
	 *            contains the (recursive) expanded and merged macro attributes
	 *            including the attribute iself
	 */
	protected internal virtual void ExpandMacro(Attribute attr, global::NGit.Attributes.Attributes result) {
		// loop detection = exists check
		if (result.ContainsKey(attr.Key)) {
			return;
		}
		// also add macro to result set, same does native git
		result.Put(attr);
		List<Attribute> expansion = expansions.Get(attr.Key);
		if (expansion == null) {
			return;
		}
		switch (attr.GetState().Ordinal()) {
		case 1 /* UNSET */:
			{
				foreach (Attribute e in expansion) {
					switch (e.GetState().Ordinal()) {
					case 0 /* SET */:
						ExpandMacro(new Attribute(e.Key, Attribute.State.UNSET), result);
						break;
					case 1 /* UNSET */:
						ExpandMacro(new Attribute(e.Key, Attribute.State.SET), result);
						break;
					case 2 /* UNSPECIFIED */:
						ExpandMacro(new Attribute(e.Key, Attribute.State.UNSPECIFIED), result);
						break;
					case 3 /* CUSTOM */:
					default:
						ExpandMacro(e, result);
						break;
					}
				}
				break;
			}
		case 3 /* CUSTOM */:
			{
				foreach (Attribute e in expansion) {
					switch (e.GetState().Ordinal()) {
					case 0 /* SET */:
					case 1 /* UNSET */:
					case 2 /* UNSPECIFIED */:
						ExpandMacro(e, result);
						break;
					case 3 /* CUSTOM */:
					default:
						ExpandMacro(new Attribute(e.Key, attr.Value), result);
						break;
					}
				}
				break;
			}
		case 2 /* UNSPECIFIED */:
			{
				foreach (Attribute e in expansion) {
					ExpandMacro(new Attribute(e.Key, Attribute.State.UNSPECIFIED), result);
				}
				break;
			}
		case 0 /* SET */:
		default:
			foreach (Attribute e in expansion) {
				ExpandMacro(e, result);
			}
			break;
		}
	}

	/*
	 * Get the {@link AttributesNode} for the current entry.
	 * <p>
	 * This method implements the fallback mechanism between the index and the
	 * working tree depending on the operation type
	 * </p>
	 *
	 * @param treeWalk
	 *            used to walk trees
	 * @param workingTreeIterator
	 *            used to walk the working tree
	 * @param dirCacheIterator
	 *            used to walk the dircache
	 * @param otherTree
	 *            another tree
	 * @return a {@link AttributesNode} of the current entry,
	 *         {@link NullPointerException} otherwise.
	 * @throws IOException
	 *             It raises an {@link IOException} if a problem appears while
	 *             parsing one on the attributes file.
	 */
	private static global::NGit.Attributes.AttributesNode AttributesNode(TreeWalk treeWalk, WorkingTreeIterator workingTreeIterator, DirCacheIterator dirCacheIterator, CanonicalTreeParser otherTree) {
		global::NGit.Attributes.AttributesNode attributesNode = null;
		switch (treeWalk.GetOperationType().Ordinal()) {
		case 1 /* CHECKIN_OP */:
			if (workingTreeIterator != null) {
				attributesNode = workingTreeIterator.EntryAttributesNode;
			}
			if (attributesNode == null && dirCacheIterator != null) {
				attributesNode = dirCacheIterator.GetEntryAttributesNode(treeWalk.ObjectReader);
			}
			if (attributesNode == null && otherTree != null) {
				attributesNode = otherTree.GetEntryAttributesNode(treeWalk.ObjectReader);
			}
			break;
		case 0 /* CHECKOUT_OP */:
			if (otherTree != null) {
				attributesNode = otherTree.GetEntryAttributesNode(treeWalk.ObjectReader);
			}
			if (attributesNode == null && dirCacheIterator != null) {
				attributesNode = dirCacheIterator.GetEntryAttributesNode(treeWalk.ObjectReader);
			}
			if (attributesNode == null && workingTreeIterator != null) {
				attributesNode = workingTreeIterator.EntryAttributesNode;
			}
			break;
		default:
			throw new System.InvalidOperationException("The only supported operation types are:" + TreeWalk.OperationType.CHECKIN_OP + "," + TreeWalk.OperationType.CHECKOUT_OP);
		}
		return attributesNode;
	}

	private static T ParentOf<T>(T node) where T : AbstractTreeIterator {
		if (node == null) {
			return default;
		}
		System.Type type = (System.Type)(object)node.GetType();
		AbstractTreeIterator parent = node.parent;
		if (type.IsInstance(parent)) {
			return ((T)type.Cast(parent));
		}
		return default;
	}

	private static T RootOf<T>(T node) where T : AbstractTreeIterator {
		if (node == null) {
			return default;
		}
		AbstractTreeIterator t = node;
		while (t != null && t.parent != null) {
			t = t.parent;
		}
		System.Type type = (System.Type)(object)node.GetType();
		if (type.IsInstance(t)) {
			return ((T)type.Cast(t));
		}
		return default;
	}
}
