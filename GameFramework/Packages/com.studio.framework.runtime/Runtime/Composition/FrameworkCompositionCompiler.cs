using System;
using System.Collections.Generic;

namespace GameFramework.Framework.Runtime
{
    internal sealed class FrameworkCompositionCompiler
    {
        private readonly IReadOnlyList<IFrameworkModule> modules;
        private readonly IReadOnlyList<Type> requiredContracts;
        private readonly List<FrameworkServiceRegistration> registrations = new List<FrameworkServiceRegistration>();
        private readonly List<FrameworkServiceRequirement> requirements = new List<FrameworkServiceRequirement>();

        public FrameworkCompositionCompiler(IReadOnlyList<IFrameworkModule> modules,
            IReadOnlyList<Type> requiredContracts)
        {
            this.modules = modules ?? throw new ArgumentNullException(nameof(modules));
            this.requiredContracts = requiredContracts ?? throw new ArgumentNullException(nameof(requiredContracts));
        }

        public FrameworkServicePlan Compile(FrameworkScope parent)
        {
            List<string> issues = new List<string>();
            Collect(issues);
            Dictionary<Type, FrameworkServiceRegistration> byContract =
                IndexServices(out List<FrameworkServiceRegistration> uniqueRegistrations, issues);
            ValidateParentConflicts(uniqueRegistrations, parent, issues);
            ValidateRequirements(byContract, parent, issues);
            ValidateDependencies(uniqueRegistrations, byContract, parent, issues);
            if (issues.Count > 0)
            {
                throw new FrameworkCompositionException(issues);
            }

            FrameworkServiceRegistration[] sorted = FrameworkServiceSorter.Sort(uniqueRegistrations);
            return new FrameworkServicePlan(sorted, requirements.ToArray());
        }

        private void Collect(List<string> issues)
        {
            foreach (IFrameworkModule module in modules)
            {
                string name = module.Name;
                if (string.IsNullOrWhiteSpace(name))
                {
                    issues.Add("A module has an empty Name and cannot be composed.");
                    continue;
                }

                FrameworkServiceCollection collection = new FrameworkServiceCollection(name);
                try
                {
                    module.Register(collection);
                }
                catch (Exception exception)
                {
                    throw new FrameworkCompositionException(new[]
                    {
                        "Module " + name + " failed during registration: " + exception.Message,
                    }, exception);
                }

                registrations.AddRange(collection.Registrations);
                foreach (Type requirement in collection.Requirements)
                {
                    requirements.Add(new FrameworkServiceRequirement(requirement, name));
                }
            }

            foreach (Type requirement in requiredContracts)
            {
                requirements.Add(new FrameworkServiceRequirement(requirement, "FrameworkCompositionBuilder"));
            }
        }

        private Dictionary<Type, FrameworkServiceRegistration> IndexServices(
            out List<FrameworkServiceRegistration> uniqueRegistrations, List<string> issues)
        {
            Dictionary<Type, FrameworkServiceRegistration> byContract =
                new Dictionary<Type, FrameworkServiceRegistration>();
            uniqueRegistrations = new List<FrameworkServiceRegistration>();
            foreach (FrameworkServiceRegistration registration in registrations)
            {
                if (byContract.TryGetValue(registration.Contract, out FrameworkServiceRegistration existing))
                {
                    issues.Add("Service contract " + registration.Contract.FullName +
                        " is registered more than once (" + existing.ModuleName + ", " +
                        registration.ModuleName + ").");
                    continue;
                }

                byContract.Add(registration.Contract, registration);
                uniqueRegistrations.Add(registration);
            }

            return byContract;
        }

        private void ValidateParentConflicts(IReadOnlyList<FrameworkServiceRegistration> registrations,
            FrameworkScope parent, List<string> issues)
        {
            if (parent == null)
            {
                return;
            }

            foreach (FrameworkServiceRegistration registration in registrations)
            {
                if (parent.ProvidesContract(registration.Contract))
                {
                    issues.Add("Service contract " + registration.Contract.FullName + " from module " +
                        registration.ModuleName + " is already provided by a parent scope.");
                }
            }
        }

        private void ValidateRequirements(IReadOnlyDictionary<Type, FrameworkServiceRegistration> services,
            FrameworkScope parent, List<string> issues)
        {
            foreach (FrameworkServiceRequirement requirement in requirements)
            {
                if (services.ContainsKey(requirement.Contract) ||
                    (parent != null && parent.ProvidesContract(requirement.Contract)))
                {
                    continue;
                }

                issues.Add("Required service " + requirement.Contract.FullName +
                    " is not registered (required by " + requirement.Source + ").");
            }
        }

        private void ValidateDependencies(IReadOnlyList<FrameworkServiceRegistration> registrations,
            IReadOnlyDictionary<Type, FrameworkServiceRegistration> services, FrameworkScope parent,
            List<string> issues)
        {
            foreach (FrameworkServiceRegistration registration in registrations)
            {
                foreach (Type dependency in registration.DependencyTypes)
                {
                    if (services.ContainsKey(dependency) ||
                        (parent != null && parent.ProvidesContract(dependency)))
                    {
                        continue;
                    }

                    issues.Add("Service " + registration.Contract.FullName + " registered by " +
                        registration.ModuleName + " requires " + dependency.FullName +
                        ", but no provider is registered.");
                }
            }
        }
    }
}
