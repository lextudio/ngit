/*
 * Copyright (C) 2008, Mike Ralphson <mike@abacus.co.uk>
 * Copyright (C) 2008, Shawn O. Pearce <spearce@spearce.org> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Transport;

using Sharpen;
using JGitText = NGit.Internal.JGitText;

/// <summary>Specification of annotated tag behavior during fetch.</summary>
public class TagOpt : Sharpen.Enum {
	/// <summary>Automatically follow tags if we fetch the thing they point at.</summary>
	/// <remarks>
	/// This is the default behavior and tries to balance the benefit of having
	/// an annotated tag against the cost of possibly objects that are only on
	/// branches we care nothing about. Annotated tags are fetched only if we can
	/// prove that we already have (or will have when the fetch completes) the
	/// object the annotated tag peels (dereferences) to.
	/// </remarks>
	[Sharpen.JavaName("AUTO_FOLLOW")] public static readonly TagOpt AutoFollow = (TagOpt)new TagOpt("").Init("AUTO_FOLLOW", 0);

	//$NON-NLS-1$
	/// <summary>Never fetch tags, even if we have the thing it points at.</summary>
	/// <remarks>
	/// This option must be requested by the user and always avoids fetching
	/// annotated tags. It is most useful if the location you are fetching from
	/// publishes annotated tags, but you are not interested in the tags and only
	/// want their branches.
	/// </remarks>
	[Sharpen.JavaName("NO_TAGS")] public static readonly TagOpt NoTags = (TagOpt)new TagOpt("--no-tags").Init("NO_TAGS", 1);

	//$NON-NLS-1$
	/// <summary>Always fetch tags, even if we do not have the thing it points at.</summary>
	/// <remarks>
	/// Unlike <see cref="TagOpt.AutoFollow"/> the tag is always obtained. This may cause
	/// hundreds of megabytes of objects to be fetched if the receiving
	/// repository does not yet have the necessary dependencies.
	/// </remarks>
	[Sharpen.JavaName("FETCH_TAGS")] public static readonly TagOpt FetchTags = (TagOpt)new TagOpt("--tags").Init("FETCH_TAGS", 2);

	private static readonly TagOpt[] values_ = { AutoFollow, NoTags, FetchTags };

	public static TagOpt[] Values() {
		return (TagOpt[])values_.Clone();
	}

	public static TagOpt ValueOf(string name) {
		return (TagOpt)Sharpen.Enum.ValueOf(typeof(TagOpt), name);
	}

	//$NON-NLS-1$
	private readonly string option;

	internal TagOpt(string o) {
		option = o;
	}

	/// <summary>Get the command line/configuration file text for this value.</summary>
	/// <returns>text that appears in the configuration file to activate this.</returns>
	public virtual string Option() {
		return option;
	}

	/// <summary>Convert a command line/configuration file text into a value instance.</summary>
	/// <param name="o">the configuration file text value.</param>
	/// <returns>the option that matches the passed parameter.</returns>
	public static TagOpt FromOption(string o) {
		if (o == null || o.Length == 0) {
			return AutoFollow;
		}
		foreach (TagOpt tagopt in Values()) {
			if (tagopt.Option().Equals(o)) {
				return tagopt;
			}
		}
		throw new System.ArgumentException(MessageFormat.Format(JGitText.Get().invalidTagOption, o));
	}
}
