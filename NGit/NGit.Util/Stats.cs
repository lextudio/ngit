/*
 * Copyright (C) 2019, Matthias Sohn <matthias.sohn@sap.com> and others
 *
 * This program and the accompanying materials are made available under the
 * terms of the Eclipse Distribution License v. 1.0 which is available at
 * https://www.eclipse.org/org/documents/edl-v10.php.
 *
 * SPDX-License-Identifier: BSD-3-Clause
 */
namespace NGit.Util;

using Sharpen;

/// <summary>
/// Simple double statistics, computed incrementally, variance and standard
/// deviation using Welford's online algorithm, see
/// https://en.wikipedia.org/wiki/Algorithms_for_calculating_variance#Welford's_online_algorithm
/// </summary>
public class Stats {
	private int n = 0;

	private double avg = 0.0;

	private double min = 0.0;

	private double max = 0.0;

	private double sum = 0.0;

	/// <summary>Add a value</summary>
	/// <param name="x">value</param>
	public virtual void Add(double x) {
		n++;
		min = n == 1 ? x : JavaMath.Min(min, x);
		max = n == 1 ? x : JavaMath.Max(max, x);
		double d = x - avg;
		avg += d / n;
		sum += d * d * (n - 1) / n;
	}

	/// <summary>Returns the number of added values</summary>
	/// <returns>the number of added values</returns>
	public virtual int Count() {
		return n;
	}

	/// <summary>Returns the smallest value added</summary>
	/// <returns>the smallest value added</returns>
	public virtual double Min() {
		if (n < 1) {
			return Double.NaN;
		}
		return min;
	}

	/// <summary>Returns the biggest value added</summary>
	/// <returns>the biggest value added</returns>
	public virtual double Max() {
		if (n < 1) {
			return Double.NaN;
		}
		return max;
	}

	/// <summary>Returns the average of the added values</summary>
	/// <returns>the average of the added values</returns>
	public virtual double Avg() {
		if (n < 1) {
			return Double.NaN;
		}
		return avg;
	}

	/// <summary>Returns the variance of the added values</summary>
	/// <returns>the variance of the added values</returns>
	public virtual double Var() {
		if (n < 2) {
			return Double.NaN;
		}
		return sum / (n - 1);
	}

	/// <summary>Returns the standard deviation of the added values</summary>
	/// <returns>the standard deviation of the added values</returns>
	public virtual double Stddev() {
		return JavaMath.Sqrt(this.Var());
	}
}
