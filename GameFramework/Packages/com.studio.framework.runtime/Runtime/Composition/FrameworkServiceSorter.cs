using System.Collections.Generic;
using System.Text;

namespace GameFramework.Framework.Runtime
{
    internal static class FrameworkServiceSorter
    {
        public static FrameworkServiceRegistration[] Sort(IReadOnlyList<FrameworkServiceRegistration> registrations)
        {
            FrameworkDependencyGraph graph = new FrameworkDependencyGraph(registrations);
            int[] order = graph.TopologicalOrder();
            if (order.Length != registrations.Count)
            {
                int[] cycle = graph.FindCycle();
                throw new FrameworkCompositionException(new[]
                {
                    "Service dependency cycle: " + FormatCycle(registrations, cycle),
                });
            }

            FrameworkServiceRegistration[] sorted = new FrameworkServiceRegistration[order.Length];
            for (int i = 0; i < order.Length; i++)
            {
                sorted[i] = registrations[order[i]];
            }

            return sorted;
        }

        private static string FormatCycle(IReadOnlyList<FrameworkServiceRegistration> registrations, int[] cycle)
        {
            if (cycle.Length == 0)
            {
                return "no cycle path could be resolved";
            }

            StringBuilder message = new StringBuilder();
            for (int i = 0; i < cycle.Length; i++)
            {
                if (i > 0)
                {
                    message.Append(" -> ");
                }

                message.Append(registrations[cycle[i]].Contract.FullName);
            }

            return message.ToString();
        }
    }
}
