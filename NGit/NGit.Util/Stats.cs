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

/*
 * Simple double statistics, computed incrementally, variance and standard
 * deviation using Welford's online algorithm, see
 * https://en.wikipedia.org/wiki/Algorithms_for_calculating_variance#Welford's_online_algorithm
 *
 * @since 5.1.9
 */
public class Stats {
	private int n = 0;

	private double avg = 0.0;

	private double min = 0.0;

	private double max = 0.0;

	private double sum = 0.0;

	/*
	 * Add a value
	 *
	 * @param x
	 *            value
	 */
	public virtual void Add(double x) {
		n++;
		min = n == 1 ? x : JavaMath.Min(min, x);
		max = n == 1 ? x : JavaMath.Max(max, x);
		double d = x - avg;
		avg += d / n;
		sum += d * d * (n - 1) / n;
	}

	/*
	 * Returns the number of added values
	 *
	 * @return  the number of added values
	 */
	public virtual int Count() {
		return n;
	}

	/*
	 * Returns the smallest value added
	 *
	 * @return the smallest value added
	 */
	public virtual double Min() {
		if (n < 1) {
			return Double.NaN;
		}
		return min;
	}

	/*
	 * Returns the biggest value added
	 *
	 * @return the biggest value added
	 */
	public virtual double Max() {
		if (n < 1) {
			return Double.NaN;
		}
		return max;
	}

	/*
	 * Returns the average of the added values
	 *
	 * @return the average of the added values
	 */
	public virtual double Avg() {
		if (n < 1) {
			return Double.NaN;
		}
		return avg;
	}

	/*
	 * Returns the variance of the added values
	 *
	 * @return the variance of the added values
	 */
	public virtual double Var() {
		if (n < 2) {
			return Double.NaN;
		}
		return sum / (n - 1);
	}

	/*
	 * Returns the standard deviation of the added values
	 *
	 * @return the standard deviation of the added values
	 */
	public virtual double Stddev() {
		return JavaMath.Sqrt(this.Var());
	}
}
