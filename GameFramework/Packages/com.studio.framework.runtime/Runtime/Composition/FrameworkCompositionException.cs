using System;
using System.Collections.Generic;
using System.Text;

namespace GameFramework.Framework.Runtime
{
    /// <summary>
    /// 模块组合无效时抛出的配置异常。Issues 保存构建期间发现的问题，避免只报告第一个缺失项。
    /// </summary>
    public sealed class FrameworkCompositionException : Exception
    {
        private static string BuildMessage(IReadOnlyList<string> issues)
        {
            if (issues == null)
            {
                throw new ArgumentNullException(nameof(issues));
            }

            StringBuilder message = new StringBuilder("Framework composition is invalid.");
            foreach (string issue in issues)
            {
                message.AppendLine();
                message.Append("- ");
                message.Append(issue);
            }

            return message.ToString();
        }

        /// <summary>
        /// 构建组合时发现的问题列表，每条包含涉及的契约和来源模块。
        /// </summary>
        public IReadOnlyList<string> Issues { get; }

        internal FrameworkCompositionException(IReadOnlyList<string> issues)
            : base(BuildMessage(issues))
        {
            Issues = issues;
        }

        internal FrameworkCompositionException(IReadOnlyList<string> issues, Exception innerException)
            : base(BuildMessage(issues), innerException)
        {
            Issues = issues;
        }
    }
}
