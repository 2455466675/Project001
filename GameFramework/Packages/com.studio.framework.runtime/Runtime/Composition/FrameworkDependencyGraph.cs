using System;
using System.Collections.Generic;

namespace GameFramework.Framework.Runtime
{
    internal sealed class FrameworkDependencyGraph
    {
        private const int Unvisited = 0;
        private const int Visiting = 1;
        private const int Visited = 2;

        private static FrameworkServiceRegistration[] Copy(IReadOnlyList<FrameworkServiceRegistration> registrations)
        {
            FrameworkServiceRegistration[] result = new FrameworkServiceRegistration[registrations.Count];
            for (int i = 0; i < result.Length; i++)
            {
                result[i] = registrations[i];
            }

            return result;
        }

        private static Dictionary<Type, int> IndexServices(FrameworkServiceRegistration[] registrations)
        {
            Dictionary<Type, int> indices = new Dictionary<Type, int>(registrations.Length);
            for (int i = 0; i < registrations.Length; i++)
            {
                indices.Add(registrations[i].Contract, i);
            }

            return indices;
        }

        private static int[] BuildCyclePath(List<int> path, int entry)
        {
            int start = path.IndexOf(entry);
            int length = path.Count - start;
            int[] cycle = new int[length + 1];
            path.CopyTo(start, cycle, 0, length);
            cycle[length] = entry;
            return cycle;
        }

        private readonly FrameworkServiceRegistration[] registrations;
        private readonly int[][] dependencies;
        private readonly int[][] dependents;
        private readonly int[] indegrees;

        public FrameworkDependencyGraph(IReadOnlyList<FrameworkServiceRegistration> registrations)
        {
            if (registrations == null)
            {
                throw new ArgumentNullException(nameof(registrations));
            }

            this.registrations = Copy(registrations);
            Dictionary<Type, int> indices = IndexServices(this.registrations);
            BuildLocalEdges(indices, out dependencies, out dependents, out indegrees);
        }

        public int[] TopologicalOrder()
        {
            int[] remaining = (int[])indegrees.Clone();
            SortedSet<int> ready = new SortedSet<int>();
            for (int i = 0; i < remaining.Length; i++)
            {
                if (remaining[i] == 0)
                {
                    ready.Add(i);
                }
            }

            List<int> order = new List<int>(remaining.Length);
            while (ready.Count > 0)
            {
                int current = ready.Min;
                ready.Remove(current);
                order.Add(current);
                foreach (int dependent in dependents[current])
                {
                    remaining[dependent]--;
                    if (remaining[dependent] == 0)
                    {
                        ready.Add(dependent);
                    }
                }
            }

            return order.ToArray();
        }

        public int[] FindCycle()
        {
            int[] states = new int[registrations.Length];
            List<int> path = new List<int>();
            for (int i = 0; i < registrations.Length; i++)
            {
                if (states[i] != Unvisited)
                {
                    continue;
                }

                if (Visit(i, states, path, out int[] cycle))
                {
                    return cycle;
                }
            }

            return Array.Empty<int>();
        }

        private void BuildLocalEdges(Dictionary<Type, int> indices, out int[][] localDependencies,
            out int[][] localDependents, out int[] localIndegrees)
        {
            localDependencies = new int[registrations.Length][];
            localDependents = new int[registrations.Length][];
            localIndegrees = new int[registrations.Length];
            List<int>[] reverse = new List<int>[registrations.Length];
            for (int i = 0; i < reverse.Length; i++)
            {
                reverse[i] = new List<int>();
            }

            for (int i = 0; i < registrations.Length; i++)
            {
                List<int> dependenciesOfService = new List<int>();
                HashSet<Type> seen = new HashSet<Type>();
                foreach (Type dependency in registrations[i].DependencyTypes)
                {
                    if (!indices.TryGetValue(dependency, out int dependencyIndex) ||
                        !seen.Add(dependency))
                    {
                        continue;
                    }

                    dependenciesOfService.Add(dependencyIndex);
                    reverse[dependencyIndex].Add(i);
                }

                localDependencies[i] = dependenciesOfService.ToArray();
                localIndegrees[i] = dependenciesOfService.Count;
            }

            for (int i = 0; i < reverse.Length; i++)
            {
                localDependents[i] = reverse[i].ToArray();
            }
        }

        private bool Visit(int node, int[] states, List<int> path, out int[] cycle)
        {
            states[node] = Visiting;
            path.Add(node);
            foreach (int dependency in dependencies[node])
            {
                if (states[dependency] == Unvisited)
                {
                    if (Visit(dependency, states, path, out cycle))
                    {
                        return true;
                    }
                }
                else if (states[dependency] == Visiting)
                {
                    cycle = BuildCyclePath(path, dependency);
                    return true;
                }
            }

            path.RemoveAt(path.Count - 1);
            states[node] = Visited;
            cycle = Array.Empty<int>();
            return false;
        }
    }
}
