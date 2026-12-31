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

/// <summary>
/// The attributes handler knows how to retrieve, parse and merge attributes from
/// the various gitattributes files. Furthermore it collects and expands macro
/// expressions. The method <see cref="AttributesHandler.Attributes"/> yields the ready processed
/// attributes for the current path represented by the
/// <see cref="TreeWalk"/>
/// </summary>
/// <remarks>
/// The implementation is based on the specifications in
/// http://git-scm.com/docs/gitattributes
/// </remarks>
public class AttributesHandler {
	[Sharpen.JavaName("MACRO_PREFIX")] private const string MacroPrefix = "[attr]";

	//$NON-NLS-1$
	[Sharpen.JavaName("BINARY_RULE_KEY")] private const string BinaryRuleKey = "binary";

	//$NON-NLS-1$
	/// <summary>
	/// This is the default binary rule that is present in any git folder
	/// <c>[attr]binary -diff -merge -text</c>
	/// </summary>
	[Sharpen.JavaName("BINARY_RULE_ATTRIBUTES")] private static readonly List<Attribute> BinaryRuleAttributes = (new AttributesRule(MacroPrefix + BinaryRuleKey, "-diff -merge -text")).Attributes;

	private readonly TreeWalk treeWalk;

	private readonly Supplier<CanonicalTreeParser> attributesTree;

	private readonly global::NGit.Attributes.AttributesNode globalNode;

	private readonly global::NGit.Attributes.AttributesNode infoNode;

	private readonly Map<string, List<Attribute>> expansions = new HashMap<string, List<Attribute>>();

	/// <summary>
	/// Create an <see cref="AttributesHandler"/> with
	/// default rules as well as merged rules from global, info and worktree root
	/// attributes
	/// </summary>
	/// <param name="treeWalk">a <see cref="TreeWalk"/></param>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	/// <remarks>
	/// Deprecated. since 6.1, use <see cref="AttributesHandler"/>
	///             instead
	/// </remarks>
	public AttributesHandler(TreeWalk treeWalk) : this(treeWalk, new SupplierLambda<CanonicalTreeParser>(() => treeWalk.GetTree<CanonicalTreeParser>(typeof(CanonicalTreeParser)))) {
	}

	/// <summary>
	/// Create an <see cref="AttributesHandler"/> with
	/// default rules as well as merged rules from global, info and worktree root
	/// attributes
	/// </summary>
	/// <param name="treeWalk">a <see cref="TreeWalk"/></param>
	/// <param name="attributesTree">the tree to read .gitattributes from</param>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	public AttributesHandler(TreeWalk treeWalk, Supplier<CanonicalTreeParser> attributesTree) {
		this.treeWalk = treeWalk;
		this.attributesTree = attributesTree;
		IAttributesNodeProvider attributesNodeProvider = treeWalk.AttributesNodeProvider;
		this.globalNode = attributesNodeProvider != null ? attributesNodeProvider.GlobalAttributesNode : null;
		this.infoNode = attributesNodeProvider != null ? attributesNodeProvider.InfoAttributesNode : null;
		global::NGit.Attributes.AttributesNode rootNode = AttributesNode(treeWalk, RootOf<WorkingTreeIterator>(treeWalk.GetTree<WorkingTreeIterator>(typeof(WorkingTreeIterator))), RootOf<DirCacheIterator>(treeWalk.GetTree<DirCacheIterator>(typeof(DirCacheIterator))), RootOf<CanonicalTreeParser>(attributesTree.Get()));
		expansions.Put(BinaryRuleKey, BinaryRuleAttributes);
		foreach (global::NGit.Attributes.AttributesNode node in new global::NGit.Attributes.AttributesNode[] { globalNode, rootNode, infoNode }) {
			if (node == null) {
				continue;
			}
			foreach (AttributesRule rule in node.Rules) {
				if (rule.Pattern.StartsWithOrdinal(MacroPrefix)) {
					expansions.Put(rule.Pattern.Substring(MacroPrefix.Length).TrimAscii(), rule.Attributes);
				}
			}
		}
	}

	/// <summary>See <see cref="TreeWalk.Attributes"/></summary>
	/// <value>
	/// the <see cref="global::NGit.Attributes.Attributes"/> for the
	///         current path represented by the
	///         <see cref="TreeWalk"/>
	/// </value>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
	public virtual global::NGit.Attributes.Attributes Attributes {
		get {
			string entryPath = treeWalk.PathString;
			bool isDirectory = (treeWalk.FileMode == FileMode.Tree);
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
				if (a.GetState() == Attribute.State.Unspecified) {
					attributes.Remove(a.Key);
				}
			}
			return attributes;
		}
	}

	/// <summary>Merges the matching GLOBAL attributes for an entry path.</summary>
	/// <param name="entryPath">
	/// the path to test. The path must be relative to this attribute
	///            node's own repository path, and in repository path format
	///            (uses '/' and not '\').
	/// </param>
	/// <param name="isDirectory">true if the target item is a directory.</param>
	/// <param name="result">
	/// that will hold the attributes matching this entry path. This
	///            method will NOT override any existing entry in attributes.
	/// </param>
	private void MergeGlobalAttributes(string entryPath, bool isDirectory, global::NGit.Attributes.Attributes result) {
		MergeAttributes(globalNode, entryPath, isDirectory, result);
	}

	/// <summary>Merges the matching INFO attributes for an entry path.</summary>
	/// <param name="entryPath">
	/// the path to test. The path must be relative to this attribute
	///            node's own repository path, and in repository path format
	///            (uses '/' and not '\').
	/// </param>
	/// <param name="isDirectory">true if the target item is a directory.</param>
	/// <param name="result">
	/// that will hold the attributes matching this entry path. This
	///            method will NOT override any existing entry in attributes.
	/// </param>
	private void MergeInfoAttributes(string entryPath, bool isDirectory, global::NGit.Attributes.Attributes result) {
		MergeAttributes(infoNode, entryPath, isDirectory, result);
	}

	/// <summary>Merges the matching working directory attributes for an entry path.</summary>
	/// <param name="entryPath">
	/// the path to test. The path must be relative to this attribute
	///            node's own repository path, and in repository path format
	///            (uses '/' and not '\').
	/// </param>
	/// <param name="nameRoot">index of the '/' preceeding the current level, or -1 if none</param>
	/// <param name="isDirectory">true if the target item is a directory.</param>
	/// <param name="workingTreeIterator">the working tree iterator</param>
	/// <param name="dirCacheIterator">the dircache iterator</param>
	/// <param name="otherTree">another tree</param>
	/// <param name="result">
	/// that will hold the attributes matching this entry path. This
	///            method will NOT override any existing entry in attributes.
	/// </param>
	/// <exception cref="System.IO.IOException">if an IO error occurred</exception>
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

	/// <summary>Merges the matching node attributes for an entry path.</summary>
	/// <param name="node">the node to scan for matches to entryPath</param>
	/// <param name="entryPath">
	/// the path to test. The path must be relative to this attribute
	///            node's own repository path, and in repository path format
	///            (uses '/' and not '\').
	/// </param>
	/// <param name="isDirectory">true if the target item is a directory.</param>
	/// <param name="result">
	/// that will hold the attributes matching this entry path. This
	///            method will NOT override any existing entry in attributes.
	/// </param>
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

	/// <summary>Expand a macro</summary>
	/// <param name="attr">a <see cref="Attribute"/></param>
	/// <param name="result">
	/// contains the (recursive) expanded and merged macro attributes
	///            including the attribute iself
	/// </param>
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
						ExpandMacro(new Attribute(e.Key, Attribute.State.Unset), result);
						break;
					case 1 /* UNSET */:
						ExpandMacro(new Attribute(e.Key, Attribute.State.Set), result);
						break;
					case 2 /* UNSPECIFIED */:
						ExpandMacro(new Attribute(e.Key, Attribute.State.Unspecified), result);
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
					ExpandMacro(new Attribute(e.Key, Attribute.State.Unspecified), result);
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

	/// <summary>Get the <see cref="global::NGit.Attributes.AttributesNode"/> for the current entry.</summary>
	/// <param name="treeWalk">used to walk trees</param>
	/// <param name="workingTreeIterator">used to walk the working tree</param>
	/// <param name="dirCacheIterator">used to walk the dircache</param>
	/// <param name="otherTree">another tree</param>
	/// <returns>
	/// a <see cref="global::NGit.Attributes.AttributesNode"/> of the current entry,
	///         <see cref="System.NullReferenceException"/> otherwise.
	/// </returns>
	/// <exception cref="System.IO.IOException">
	/// It raises an <see cref="System.IO.IOException"/> if a problem appears while
	///             parsing one on the attributes file.
	/// </exception>
	/// <remarks>
	/// This method implements the fallback mechanism between the index and the
	/// working tree depending on the operation type
	/// </remarks>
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
			throw new System.InvalidOperationException("The only supported operation types are:" + TreeWalk.OperationType.CheckinOp + "," + TreeWalk.OperationType.CheckoutOp);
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
