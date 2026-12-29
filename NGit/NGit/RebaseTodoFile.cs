/*
 * Copyright (C) 2013, Christian Halstrick <christian.halstrick@sap.com> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit;

using Sharpen;
using IO = NGit.Util.IO;
using RawParseUtils = NGit.Util.RawParseUtils;

/*
 * Offers methods to read and write files formatted like the git-rebase-todo
 * file
 *
 * @since 3.2
 */
public class RebaseTodoFile {
	private Repository repo;

	/*
	 * Constructor for RebaseTodoFile.
	 *
	 * @param repo
	 *            a {@link org.eclipse.jgit.lib.Repository} object.
	 */
	public RebaseTodoFile(Repository repo) {
		this.repo = repo;
	}

	/*
	 * Read a file formatted like the git-rebase-todo file. The "done" file is
	 * also formatted like the git-rebase-todo file. These files can be found in
	 * .git/rebase-merge/ or .git/rebase-append/ folders.
	 *
	 * @param path
	 *            path to the file relative to the repository's git-dir. E.g.
	 *            "rebase-merge/git-rebase-todo" or "rebase-append/done"
	 * @param includeComments
	 *            <code>true</code> if also comments should be reported
	 * @return the list of steps
	 * @throws java.io.IOException
	 *             if an IO error occurred
	 */
	public virtual List<RebaseTodoLine> ReadRebaseTodo(string path, bool includeComments) {
		byte[] buf = IO.ReadFully(new File(repo.GetDirectory(), path));
		int ptr = 0;
		int tokenBegin = 0;
		List<RebaseTodoLine> r = new ArrayList<RebaseTodoLine>();
		while (ptr < buf.Length) {
			tokenBegin = ptr;
			ptr = RawParseUtils.NextLF(buf, ptr);
			int lineStart = tokenBegin;
			int lineEnd = ptr - 2;
			if (lineEnd >= 0 && buf[lineEnd] == '\r') {
				lineEnd--;
			}
			// Handle comments
			if (buf[tokenBegin] == '#') {
				if (includeComments) {
					ParseComments(buf, tokenBegin, r, lineEnd);
				}
			}
			else {
				// skip leading spaces+tabs+cr
				tokenBegin = NextParsableToken(buf, tokenBegin, lineEnd);
				// Handle empty lines (maybe empty after skipping leading
				// whitespace)
				if (tokenBegin == -1) {
					if (includeComments) {
						r.Add(new RebaseTodoLine(RawParseUtils.Decode(buf, lineStart, 1 + lineEnd)));
					}
					continue;
				}
				RebaseTodoLine line = ParseLine(buf, tokenBegin, lineEnd);
				if (line == null) {
					continue;
				}
				r.Add(line);
			}
		}
		return r;
	}

	private static void ParseComments(byte[] buf, int tokenBegin, List<RebaseTodoLine> r, int lineEnd) {
		RebaseTodoLine line = null;
		string commentString = RawParseUtils.Decode(buf, tokenBegin, lineEnd + 1);
		try {
			int skip = tokenBegin + 1;
			// skip '#'
			skip = NextParsableToken(buf, skip, lineEnd);
			if (skip != -1) {
				// try to parse the line as non-comment
				line = ParseLine(buf, skip, lineEnd);
				if (line != null) {
					// successfully parsed as non-comment line
					// mark this line as a comment explicitly
					line.SetAction(RebaseTodoLine.Action.COMMENT);
					// use the read line as comment string
					line.SetComment(commentString);
				}
			}
		}
		catch (System.Exception e) when (!Sharpen.Throwables.IsError(e)) {
			// parsing as non-comment line failed
			line = null;
		}
		finally {
			if (line == null) {
				line = new RebaseTodoLine(commentString);
			}
			r.Add(line);
		}
	}

	/*
	 * Skip leading space, tab, CR and LF characters
	 *
	 * @param buf
	 *            byte buffer
	 * @param tokenBegin
	 *            index of token begin
	 * @param lineEnd
	 *            index of line end
	 * @return the token within the range of the given {@code buf} that doesn't
	 *         need to be skipped, {@code -1} if no such token found within the
	 *         range (i.e. empty line)
	 */
	private static int NextParsableToken(byte[] buf, int tokenBegin, int lineEnd) {
		while (tokenBegin <= lineEnd && (buf[tokenBegin] == ' ' || buf[tokenBegin] == '\t' || buf[tokenBegin] == '\r')) {
			tokenBegin++;
		}
		if (tokenBegin > lineEnd) {
			return -1;
		}
		return tokenBegin;
	}

	private static RebaseTodoLine ParseLine(byte[] buf, int tokenBegin, int lineEnd) {
		RebaseTodoLine.Action action = null;
		AbbreviatedObjectId commit = null;
		int nextSpace = RawParseUtils.Next(buf, tokenBegin, ' ');
		int tokenCount = 0;
		while (tokenCount < 3 && nextSpace <= lineEnd) {
			switch (tokenCount) {
			case 0:
				string actionToken = Strings.New(buf, tokenBegin, nextSpace - tokenBegin - 1, StandardCharsets.UTF_8);
				tokenBegin = nextSpace;
				action = RebaseTodoLine.Action.Parse(actionToken);
				if (action == null) {
					return null;
				}
				// parsing failed
				break;
			case 1:
				nextSpace = RawParseUtils.Next(buf, tokenBegin, ' ');
				string commitToken;
				if (nextSpace > lineEnd + 1) {
					commitToken = Strings.New(buf, tokenBegin, lineEnd - tokenBegin + 1, StandardCharsets.UTF_8);
				}
				else {
					commitToken = Strings.New(buf, tokenBegin, nextSpace - tokenBegin - 1, StandardCharsets.UTF_8);
				}
				tokenBegin = nextSpace;
				commit = AbbreviatedObjectId.FromString(commitToken);
				break;
			case 2:
				return new RebaseTodoLine(action, commit, RawParseUtils.Decode(buf, tokenBegin, 1 + lineEnd));
			}
			tokenCount++;
		}
		if (tokenCount == 2) {
			return new RebaseTodoLine(action, commit, "");
		}
		//$NON-NLS-1$
		return null;
	}

	/*
	 * Write a file formatted like a git-rebase-todo file.
	 *
	 * @param path
	 *            path to the file relative to the repository's git-dir. E.g.
	 *            "rebase-merge/git-rebase-todo" or "rebase-append/done"
	 * @param steps
	 *            the steps to be written
	 * @param append
	 *            whether to append to an existing file or to write a new file
	 * @throws java.io.IOException
	 *             if an IO error occurred
	 */
	public virtual void WriteRebaseTodoFile(string path, List<RebaseTodoLine> steps, bool append) {
		using (OutputStream fw = new BufferedOutputStream(new FileOutputStream(new File(repo.GetDirectory(), path), append)))
		{
			StringBuilder sb = new StringBuilder();
			foreach (RebaseTodoLine step in steps) {
				sb.SetLength(0);
				if (RebaseTodoLine.Action.COMMENT.Equals(step.action)) {
					sb.Append(step.GetComment());
				}
				else {
					sb.Append(step.GetAction().ToToken());
					sb.Append(" ");
					//$NON-NLS-1$
					sb.Append(step.GetCommit().Name());
					sb.Append(" ");
					//$NON-NLS-1$
					sb.Append(step.GetShortMessage().TrimAscii());
				}
				sb.Append('\n');
				fw.Write(Constants.Encode(sb.ToString()));
			}
		}
	}
}
