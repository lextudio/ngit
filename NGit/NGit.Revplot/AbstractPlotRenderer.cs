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
using Ref = NGit.Ref;
using RevFlag = NGit.Revwalk.RevFlag;

/*
 * Basic commit graph renderer for graphical user interfaces.
 * <p>
 * Lanes are drawn as columns left-to-right in the graph, and the commit short
 * message is drawn to the right of the lane lines for this cell. It is assumed
 * that the commits are being drawn as rows of some sort of table.
 * <p>
 * Client applications can subclass this implementation to provide the necessary
 * drawing primitives required to display a commit graph. Most of the graph
 * layout is handled by this class, allowing applications to implement only a
 * handful of primitive stubs.
 * <p>
 * This class is suitable for us within an AWT TableCellRenderer or within a SWT
 * PaintListener registered on a Table instance. It is meant to rubber stamp the
 * graphics necessary for one row of a plotted commit list.
 * <p>
 * Subclasses should call {@link #paintCommit(PlotCommit, int)} after they have
 * otherwise configured their instance to draw one commit into the current
 * location.
 * <p>
 * All drawing methods assume the coordinate space for the current commit's cell
 * starts at (upper left corner is) 0,0. If this is not true (like say in SWT)
 * the implementation must perform the cell offset computations within the
 * various draw methods.
 *
 * @param <TLane>
 *            type of lane being used by the application.
 * @param <TColor>
 *            type of color object used by the graphics library.
 */
public abstract class AbstractPlotRenderer<TLane, TColor> where TLane : PlotLane {
	/*
	 * Paint one commit using the underlying graphics library.
	 *
	 * @param commit
	 *            the commit to render in this cell. Must not be null.
	 * @param h
	 *            total height (in pixels) of this cell.
	 */
	protected internal virtual void PaintCommit(PlotCommit commit, int h) {
		int dotSize = AbstractPlotRenderer.ComputeDotSize(h);
		TLane myLane = (TLane)(object)commit.GetLane();
		int myLaneX = AbstractPlotRenderer.LaneC(myLane);
		TColor myColor = LaneColor(myLane);
		int maxCenter = myLaneX;
		foreach (PlotLane passing in commit.passingLanes) {
			TLane passingLane = (TLane)(object)passing;
			int cx = AbstractPlotRenderer.LaneC(passingLane);
			TColor c = LaneColor(passingLane);
			DrawLine(c, cx, 0, cx, h, AbstractPlotRenderer.LINE_WIDTH);
			maxCenter = JavaMath.Max(maxCenter, cx);
		}
		int dotX = myLaneX - dotSize / 2 - 1;
		int dotY = (h - dotSize) / 2;
		int nParent = commit.GetParentCount();
		if (nParent > 0) {
			DrawLine(myColor, myLaneX, h, myLaneX, (h + dotSize) / 2, AbstractPlotRenderer.LINE_WIDTH);
			foreach (PlotLane mergingLane in commit.mergingLanes) {
				TLane pLane = (TLane)(object)mergingLane;
				TColor pColor = LaneColor(pLane);
				int cx = AbstractPlotRenderer.LaneC(pLane);
				if (JavaMath.Abs(myLaneX - cx) > AbstractPlotRenderer.LANE_WIDTH) {
					int ix;
					if (myLaneX < cx) {
						ix = cx - AbstractPlotRenderer.LANE_WIDTH / 2;
					}
					else {
						ix = cx + AbstractPlotRenderer.LANE_WIDTH / 2;
					}
					DrawLine(pColor, myLaneX, h / 2, ix, h / 2, AbstractPlotRenderer.LINE_WIDTH);
					DrawLine(pColor, ix, h / 2, cx, h, AbstractPlotRenderer.LINE_WIDTH);
				}
				else {
					DrawLine(pColor, myLaneX, h / 2, cx, h, AbstractPlotRenderer.LINE_WIDTH);
				}
				maxCenter = JavaMath.Max(maxCenter, cx);
			}
		}
		if (commit.GetChildCount() > 0) {
			foreach (PlotLane forkingOffLane in commit.forkingOffLanes) {
				TLane childLane = (TLane)(object)forkingOffLane;
				TColor cColor = LaneColor(childLane);
				int cx = AbstractPlotRenderer.LaneC(childLane);
				if (JavaMath.Abs(myLaneX - cx) > AbstractPlotRenderer.LANE_WIDTH) {
					int ix;
					if (myLaneX < cx) {
						ix = cx - AbstractPlotRenderer.LANE_WIDTH / 2;
					}
					else {
						ix = cx + AbstractPlotRenderer.LANE_WIDTH / 2;
					}
					DrawLine(cColor, myLaneX, h / 2, ix, h / 2, AbstractPlotRenderer.LINE_WIDTH);
					DrawLine(cColor, ix, h / 2, cx, 0, AbstractPlotRenderer.LINE_WIDTH);
				}
				else {
					DrawLine(cColor, myLaneX, h / 2, cx, 0, AbstractPlotRenderer.LINE_WIDTH);
				}
				maxCenter = JavaMath.Max(maxCenter, cx);
			}
			int nonForkingChildren = commit.GetChildCount() - commit.forkingOffLanes.Length;
			if (nonForkingChildren > 0) {
				DrawLine(myColor, myLaneX, 0, myLaneX, dotY, AbstractPlotRenderer.LINE_WIDTH);
			}
		}
		if (commit.Has(RevFlag.UNINTERESTING)) {
			DrawBoundaryDot(dotX, dotY, dotSize, dotSize);
		}
		else {
			DrawCommitDot(dotX, dotY, dotSize, dotSize);
		}
		int textx = JavaMath.Max(maxCenter + AbstractPlotRenderer.LANE_WIDTH / 2, dotX + dotSize) + 8;
		int n = commit.refs.Length;
		for (int i = 0; i < n; ++i) {
			textx += DrawLabel(textx + dotSize, h / 2, commit.refs[i]);
		}
		string msg = commit.GetShortMessage();
		DrawText(msg, textx + dotSize, h);
	}

	/*
	 * Draw a decoration for the Ref ref at x,y
	 *
	 * @param x
	 *            left
	 * @param y
	 *            top
	 * @param ref
	 *            A peeled ref
	 * @return width of label in pixels
	 */
	protected internal abstract int DrawLabel(int x, int y, Ref @ref);

	/*
	 * Obtain the color reference used to paint this lane.
	 * <p>
	 * Colors returned by this method will be passed to the other drawing
	 * primitives, so the color returned should be application specific.
	 * <p>
	 * If a null lane is supplied the return value must still be acceptable to a
	 * drawing method. Usually this means the implementation should return a
	 * default color.
	 *
	 * @param myLane
	 *            the current lane. May be null.
	 * @return graphics specific color reference. Must be a valid color.
	 */
	protected internal abstract TColor LaneColor(TLane myLane);

	/*
	 * Draw a single line within this cell.
	 *
	 * @param color
	 *            the color to use while drawing the line.
	 * @param x1
	 *            starting X coordinate, 0 based.
	 * @param y1
	 *            starting Y coordinate, 0 based.
	 * @param x2
	 *            ending X coordinate, 0 based.
	 * @param y2
	 *            ending Y coordinate, 0 based.
	 * @param width
	 *            number of pixels wide for the line. Always at least 1.
	 */
	protected internal abstract void DrawLine(TColor color, int x1, int y1, int x2, int y2, int width);

	/*
	 * Draw a single commit dot.
	 * <p>
	 * Usually the commit dot is a filled oval in blue, then a drawn oval in
	 * black, using the same coordinates for both operations.
	 *
	 * @param x
	 *            upper left of the oval's bounding box.
	 * @param y
	 *            upper left of the oval's bounding box.
	 * @param w
	 *            width of the oval's bounding box.
	 * @param h
	 *            height of the oval's bounding box.
	 */
	protected internal abstract void DrawCommitDot(int x, int y, int w, int h);

	/*
	 * Draw a single boundary commit (aka uninteresting commit) dot.
	 * <p>
	 * Usually a boundary commit dot is a light gray oval with a white center.
	 *
	 * @param x
	 *            upper left of the oval's bounding box.
	 * @param y
	 *            upper left of the oval's bounding box.
	 * @param w
	 *            width of the oval's bounding box.
	 * @param h
	 *            height of the oval's bounding box.
	 */
	protected internal abstract void DrawBoundaryDot(int x, int y, int w, int h);

	/*
	 * Draw a single line of text.
	 * <p>
	 * The font and colors used to render the text are left up to the
	 * implementation.
	 *
	 * @param msg
	 *            the text to draw. Does not contain LFs.
	 * @param x
	 *            first pixel from the left that the text can be drawn at.
	 *            Character data must not appear before this position.
	 * @param y
	 *            pixel coordinate of the baseline of the text. Implementations
	 *            must adjust this coordinate to account for the way their
	 *            implementation handles font rendering.
	 */
	protected internal abstract void DrawText(string msg, int x, int y);
}

public static class AbstractPlotRenderer {
	internal const int LANE_WIDTH = 14;

	internal const int LINE_WIDTH = 2;

	internal const int LEFT_PAD = 2;

	internal static int ComputeDotSize(int h) {
		int d = (int)(JavaMath.Min(h, AbstractPlotRenderer.LANE_WIDTH) * 0.50f);
		d += (d & 1);
		return d;
	}

	internal static int LaneX(PlotLane myLane) {
		int p = myLane != null ? myLane.GetPosition() : 0;
		return AbstractPlotRenderer.LEFT_PAD + AbstractPlotRenderer.LANE_WIDTH * p;
	}

	internal static int LaneC(PlotLane myLane) {
		return AbstractPlotRenderer.LaneX(myLane) + AbstractPlotRenderer.LANE_WIDTH / 2;
	}
}
