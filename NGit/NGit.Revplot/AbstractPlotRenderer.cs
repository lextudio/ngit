/*
 * Copyright (C) 2008, 2014 Shawn O. Pearce <spearce@spearce.org> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Revplot;

using Sharpen;
using IRef = NGit.IRef;
using RevFlag = NGit.Revwalk.RevFlag;

/// <summary>Basic commit graph renderer for graphical user interfaces.</summary>
/// <typeparam name="TLane">type of lane being used by the application.</typeparam>
/// <typeparam name="TColor">type of color object used by the graphics library.</typeparam>
/// <remarks>
/// <para>
/// Lanes are drawn as columns left-to-right in the graph, and the commit short
/// message is drawn to the right of the lane lines for this cell. It is assumed
/// that the commits are being drawn as rows of some sort of table.
/// </para><para>
/// Client applications can subclass this implementation to provide the necessary
/// drawing primitives required to display a commit graph. Most of the graph
/// layout is handled by this class, allowing applications to implement only a
/// handful of primitive stubs.
/// </para><para>
/// This class is suitable for us within an AWT TableCellRenderer or within a SWT
/// PaintListener registered on a Table instance. It is meant to rubber stamp the
/// graphics necessary for one row of a plotted commit list.
/// </para><para>
/// Subclasses should call <see cref="AbstractPlotRenderer{TLane,TColor}.PaintCommit"/> after they have
/// otherwise configured their instance to draw one commit into the current
/// location.
/// </para><para>
/// All drawing methods assume the coordinate space for the current commit's cell
/// starts at (upper left corner is) 0,0. If this is not true (like say in SWT)
/// the implementation must perform the cell offset computations within the
/// various draw methods.</para>
/// </remarks>
public abstract class AbstractPlotRenderer<TLane, TColor> where TLane : PlotLane {
	/// <summary>Paint one commit using the underlying graphics library.</summary>
	/// <param name="commit">the commit to render in this cell. Must not be null.</param>
	/// <param name="h">total height (in pixels) of this cell.</param>
	protected internal virtual void PaintCommit(PlotCommit commit, int h) {
		int dotSize = AbstractPlotRenderer.ComputeDotSize(h);
		TLane myLane = (TLane)(object)commit.Lane;
		int myLaneX = AbstractPlotRenderer.LaneC(myLane);
		TColor myColor = LaneColor(myLane);
		int maxCenter = myLaneX;
		foreach (PlotLane passing in commit.passingLanes) {
			TLane passingLane = (TLane)(object)passing;
			int cx = AbstractPlotRenderer.LaneC(passingLane);
			TColor c = LaneColor(passingLane);
			DrawLine(c, cx, 0, cx, h, AbstractPlotRenderer.LineWidth);
			maxCenter = JavaMath.Max(maxCenter, cx);
		}
		int dotX = myLaneX - dotSize / 2 - 1;
		int dotY = (h - dotSize) / 2;
		int nParent = commit.ParentCount;
		if (nParent > 0) {
			DrawLine(myColor, myLaneX, h, myLaneX, (h + dotSize) / 2, AbstractPlotRenderer.LineWidth);
			foreach (PlotLane mergingLane in commit.mergingLanes) {
				TLane pLane = (TLane)(object)mergingLane;
				TColor pColor = LaneColor(pLane);
				int cx = AbstractPlotRenderer.LaneC(pLane);
				if (JavaMath.Abs(myLaneX - cx) > AbstractPlotRenderer.LaneWidth) {
					int ix;
					if (myLaneX < cx) {
						ix = cx - AbstractPlotRenderer.LaneWidth / 2;
					}
					else {
						ix = cx + AbstractPlotRenderer.LaneWidth / 2;
					}
					DrawLine(pColor, myLaneX, h / 2, ix, h / 2, AbstractPlotRenderer.LineWidth);
					DrawLine(pColor, ix, h / 2, cx, h, AbstractPlotRenderer.LineWidth);
				}
				else {
					DrawLine(pColor, myLaneX, h / 2, cx, h, AbstractPlotRenderer.LineWidth);
				}
				maxCenter = JavaMath.Max(maxCenter, cx);
			}
		}
		if (commit.ChildCount > 0) {
			foreach (PlotLane forkingOffLane in commit.forkingOffLanes) {
				TLane childLane = (TLane)(object)forkingOffLane;
				TColor cColor = LaneColor(childLane);
				int cx = AbstractPlotRenderer.LaneC(childLane);
				if (JavaMath.Abs(myLaneX - cx) > AbstractPlotRenderer.LaneWidth) {
					int ix;
					if (myLaneX < cx) {
						ix = cx - AbstractPlotRenderer.LaneWidth / 2;
					}
					else {
						ix = cx + AbstractPlotRenderer.LaneWidth / 2;
					}
					DrawLine(cColor, myLaneX, h / 2, ix, h / 2, AbstractPlotRenderer.LineWidth);
					DrawLine(cColor, ix, h / 2, cx, 0, AbstractPlotRenderer.LineWidth);
				}
				else {
					DrawLine(cColor, myLaneX, h / 2, cx, 0, AbstractPlotRenderer.LineWidth);
				}
				maxCenter = JavaMath.Max(maxCenter, cx);
			}
			int nonForkingChildren = commit.ChildCount - commit.forkingOffLanes.Length;
			if (nonForkingChildren > 0) {
				DrawLine(myColor, myLaneX, 0, myLaneX, dotY, AbstractPlotRenderer.LineWidth);
			}
		}
		if (commit.Has(RevFlag.Uninteresting)) {
			DrawBoundaryDot(dotX, dotY, dotSize, dotSize);
		}
		else {
			DrawCommitDot(dotX, dotY, dotSize, dotSize);
		}
		int textx = JavaMath.Max(maxCenter + AbstractPlotRenderer.LaneWidth / 2, dotX + dotSize) + 8;
		int n = commit.refs.Length;
		for (int i = 0; i < n; ++i) {
			textx += DrawLabel(textx + dotSize, h / 2, commit.refs[i]);
		}
		string msg = commit.ShortMessage;
		DrawText(msg, textx + dotSize, h);
	}

	/// <summary>Draw a decoration for the Ref ref at x,y</summary>
	/// <param name="x">left</param>
	/// <param name="y">top</param>
	/// <param name="ref">A peeled ref</param>
	/// <returns>width of label in pixels</returns>
	protected internal abstract int DrawLabel(int x, int y, IRef @ref);

	/// <summary>Obtain the color reference used to paint this lane.</summary>
	/// <param name="myLane">the current lane. May be null.</param>
	/// <returns>graphics specific color reference. Must be a valid color.</returns>
	/// <remarks>
	/// <para>
	/// Colors returned by this method will be passed to the other drawing
	/// primitives, so the color returned should be application specific.
	/// </para><para>
	/// If a null lane is supplied the return value must still be acceptable to a
	/// drawing method. Usually this means the implementation should return a
	/// default color.</para>
	/// </remarks>
	protected internal abstract TColor LaneColor(TLane myLane);

	/// <summary>Draw a single line within this cell.</summary>
	/// <param name="color">the color to use while drawing the line.</param>
	/// <param name="x1">starting X coordinate, 0 based.</param>
	/// <param name="y1">starting Y coordinate, 0 based.</param>
	/// <param name="x2">ending X coordinate, 0 based.</param>
	/// <param name="y2">ending Y coordinate, 0 based.</param>
	/// <param name="width">number of pixels wide for the line. Always at least 1.</param>
	protected internal abstract void DrawLine(TColor color, int x1, int y1, int x2, int y2, int width);

	/// <summary>Draw a single commit dot.</summary>
	/// <param name="x">upper left of the oval's bounding box.</param>
	/// <param name="y">upper left of the oval's bounding box.</param>
	/// <param name="w">width of the oval's bounding box.</param>
	/// <param name="h">height of the oval's bounding box.</param>
	/// <remarks>
	/// Usually the commit dot is a filled oval in blue, then a drawn oval in
	/// black, using the same coordinates for both operations.
	/// </remarks>
	protected internal abstract void DrawCommitDot(int x, int y, int w, int h);

	/// <summary>Draw a single boundary commit (aka uninteresting commit) dot.</summary>
	/// <param name="x">upper left of the oval's bounding box.</param>
	/// <param name="y">upper left of the oval's bounding box.</param>
	/// <param name="w">width of the oval's bounding box.</param>
	/// <param name="h">height of the oval's bounding box.</param>
	/// <remarks>Usually a boundary commit dot is a light gray oval with a white center.</remarks>
	protected internal abstract void DrawBoundaryDot(int x, int y, int w, int h);

	/// <summary>Draw a single line of text.</summary>
	/// <param name="msg">the text to draw. Does not contain LFs.</param>
	/// <param name="x">
	/// first pixel from the left that the text can be drawn at.
	///            Character data must not appear before this position.
	/// </param>
	/// <param name="y">
	/// pixel coordinate of the baseline of the text. Implementations
	///            must adjust this coordinate to account for the way their
	///            implementation handles font rendering.
	/// </param>
	/// <remarks>
	/// The font and colors used to render the text are left up to the
	/// implementation.
	/// </remarks>
	protected internal abstract void DrawText(string msg, int x, int y);
}

public static class AbstractPlotRenderer {
	[Sharpen.JavaName("LANE_WIDTH")] internal const int LaneWidth = 14;

	[Sharpen.JavaName("LINE_WIDTH")] internal const int LineWidth = 2;

	[Sharpen.JavaName("LEFT_PAD")] internal const int LeftPad = 2;

	internal static int ComputeDotSize(int h) {
		int d = (int)(JavaMath.Min(h, AbstractPlotRenderer.LaneWidth) * 0.50f);
		d += (d & 1);
		return d;
	}

	internal static int LaneX(PlotLane myLane) {
		int p = myLane != null ? myLane.Position : 0;
		return AbstractPlotRenderer.LeftPad + AbstractPlotRenderer.LaneWidth * p;
	}

	internal static int LaneC(PlotLane myLane) {
		return AbstractPlotRenderer.LaneX(myLane) + AbstractPlotRenderer.LaneWidth / 2;
	}
}
