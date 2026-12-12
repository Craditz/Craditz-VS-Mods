#nullable enable

using System;
using System.Collections.Generic;

namespace FeralKinshipCompanions;

internal readonly record struct DiningMealOption(int StockIndex, float Restored);
internal sealed record DiningForecastDiner(float FoodLevel, double FullFoodHours, DiningMealOption[] Meals);
internal sealed record DiningForecastProjection(double?[] Shortages, double CheckedThroughHours);

internal static class DiningFoodForecast
{
    internal static DiningForecastProjection Project(int[] stock, IReadOnlyList<DiningForecastDiner> diners,
        float seekLevel, double horizon)
    {
        var remaining = (int[])stock.Clone();
        var shortage = new double?[diners.Count];
        var mealIndex = new int[diners.Count];
        var levels = new float[diners.Count];
        var queue = new PriorityQueue<int, (double Hours, int Order)>();
        for (int i = 0; i < diners.Count; i++)
        {
            var diner = diners[i];
            if (diner.Meals.Length == 0)
            {
                shortage[i] = 0;
                continue;
            }
            float level = Math.Clamp(diner.FoodLevel, 0, 1);
            levels[i] = Math.Min(level, seekLevel);
            queue.Enqueue(i, (Math.Max(0, level - seekLevel) * diner.FullFoodHours, i));
        }

        // Each simulated meal spends one item from the same stock for everyone.
        // Advance both time and stock without ever touching a live inventory.
        const int mealBudget = 4096;
        int meals = 0;
        while (queue.TryDequeue(out int i, out var next) && next.Hours <= horizon)
        {
            var diner = diners[i];
            int option = mealIndex[i];
            while (option < diner.Meals.Length && remaining[diner.Meals[option].StockIndex] == 0) option++;
            mealIndex[i] = option;
            if (option == diner.Meals.Length)
            {
                shortage[i] = next.Hours;
                continue;
            }
            if (meals++ >= mealBudget) return new DiningForecastProjection(shortage, next.Hours);

            var meal = diner.Meals[option];
            remaining[meal.StockIndex]--;
            float fedLevel = Math.Min(1, levels[i] + meal.Restored);
            levels[i] = Math.Min(fedLevel, seekLevel);
            double interval = Math.Max(0, fedLevel - seekLevel) * diner.FullFoodHours;
            queue.Enqueue(i, (next.Hours + interval, i));
        }

        return new DiningForecastProjection(shortage, horizon);
    }
}
