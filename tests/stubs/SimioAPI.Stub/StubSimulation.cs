using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

// Simulación sintética y determinista para que simio_run_experiment tenga
// estadísticas plausibles sin motor real. Las cifras son ilustrativas.
namespace SimioAPI
{
    internal sealed class StubStatRow
    {
        public StubStatRow(
            string objectType,
            string objectName,
            string dataItem,
            string dataSource,
            string statisticCategory,
            string statisticType,
            double average,
            double minimum,
            double maximum,
            double standardDeviation,
            double halfWidth)
        {
            ObjectType = objectType;
            ObjectName = objectName;
            DataItem = dataItem;
            DataSource = dataSource;
            StatisticCategory = statisticCategory;
            StatisticType = statisticType;
            Average = Round(average);
            Minimum = Round(minimum);
            Maximum = Round(maximum);
            StandardDeviation = Round(standardDeviation);
            HalfWidth = Round(halfWidth);
        }

        public string ObjectType { get; }
        public string ObjectName { get; }
        public string DataItem { get; }
        public string DataSource { get; }
        public string StatisticCategory { get; }
        public string StatisticType { get; }
        public double Average { get; }
        public double Minimum { get; }
        public double Maximum { get; }
        public double StandardDeviation { get; }
        public double HalfWidth { get; }

        private static double Round(double value) => Math.Round(value, 3, MidpointRounding.AwayFromZero);
    }

    internal static class StubSimulation
    {
        public static void Run(StubModel model, List<StubScenario> scenarios)
        {
            var servers = model.Dto.Objects
                .Where(o => string.Equals(o.Type, "Server", StringComparison.OrdinalIgnoreCase))
                .ToList();
            var sources = model.Dto.Objects
                .Where(o => string.Equals(o.Type, "Source", StringComparison.OrdinalIgnoreCase))
                .ToList();

            double defaultProcessing = Average(servers.Select(s => PropDouble(s, "ProcessingTime", 5.0)), 5.0);
            double interarrival = Math.Max(0.0001, Average(sources.Select(s => PropDouble(s, "InterarrivalTime", 10.0)), 10.0));
            double entitiesPerArrival = Math.Max(0.0001, Average(sources.Select(s => PropDouble(s, "EntitiesPerArrival", 1.0)), 1.0));
            double lambdaPerMinute = entitiesPerArrival / interarrival;

            int scenarioIndex = 0;
            foreach (var scenario in scenarios)
            {
                int replications = Math.Max(1, scenario.ReplicationsRequired);
                scenario.ReplicationsCompleted = replications;
                scenario.Rows.Clear();

                // Variación determinista entre escenarios (el nombre no altera el resultado).
                double jitter = 1.0 + ((scenarioIndex % 3) - 1) * 0.025;

                foreach (var server in servers)
                {
                    double processing = Math.Max(0.01, PropDouble(server, "ProcessingTime", defaultProcessing));
                    double capacity = Math.Max(1.0, PropDouble(server, "InitialCapacity", 1.0));
                    double rho = Clamp(lambdaPerMinute * processing / capacity * jitter, 0.05, 0.965);
                    double queue = rho * rho / (1.0 - rho);
                    double waitHours = queue / Math.Max(lambdaPerMinute, 0.0001) / 60.0;
                    double utilization = rho * 100.0;
                    double timeInSystem = processing / 60.0 + waitHours;

                    scenario.Rows.Add(new StubStatRow(
                        "Server", server.Name, "ScheduledUtilization", "Output", "Resource", "Percent",
                        utilization, utilization - 3.2, Math.Min(100.0, utilization + 2.4), 1.9, 1.1));
                    scenario.Rows.Add(new StubStatRow(
                        "Server", server.Name, "NumberInStation", "InputBuffer", "Resource", "Average",
                        queue + rho, Math.Max(0.0, (queue + rho) * 0.6), queue + rho + 2.5, queue * 0.18 + 0.1, queue * 0.09 + 0.1));
                    scenario.Rows.Add(new StubStatRow(
                        "Server", server.Name, "TimeInSystem", "Output", "Tally", "Average (Hours)",
                        timeInSystem, timeInSystem * 0.7, timeInSystem * 1.4, timeInSystem * 0.08, timeInSystem * 0.04));
                }

                scenarioIndex++;
            }
        }

        private static double PropDouble(ObjectDto obj, string key, double fallback)
        {
            if (obj?.Properties == null || !obj.Properties.TryGetValue(key, out var raw) || string.IsNullOrWhiteSpace(raw))
                return fallback;
            return double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ? value : fallback;
        }

        private static double Average(IEnumerable<double> values, double fallback)
        {
            var list = values.ToList();
            return list.Count == 0 ? fallback : list.Average();
        }

        private static double Clamp(double value, double min, double max)
        {
            if (double.IsNaN(value)) return min;
            return Math.Min(max, Math.Max(min, value));
        }
    }
}
