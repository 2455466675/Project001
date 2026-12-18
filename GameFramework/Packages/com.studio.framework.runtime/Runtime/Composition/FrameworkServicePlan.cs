using System;
using System.Collections.Generic;

namespace GameFramework.Framework.Runtime
{
    /// <summary>
    /// 经过校验和依赖排序的不可变服务计划。计划只保存登记信息和工厂，实例在作用域启动时创建。
    /// </summary>
    public sealed class FrameworkServicePlan
    {
        private readonly FrameworkServiceRegistration[] registrations;
        private readonly FrameworkServiceRequirement[] requirements;

        internal IReadOnlyList<FrameworkServiceRegistration> Registrations => registrations;

        internal IReadOnlyList<FrameworkServiceRequirement> Requirements => requirements;

        internal FrameworkServicePlan(FrameworkServiceRegistration[] registrations,
            FrameworkServiceRequirement[] requirements)
        {
            this.registrations = registrations ?? throw new ArgumentNullException(nameof(registrations));
            this.requirements = requirements ?? throw new ArgumentNullException(nameof(requirements));
        }

        internal bool ProvidesContract(Type contract)
        {
            foreach (FrameworkServiceRegistration registration in registrations)
            {
                if (registration.Contract == contract)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
