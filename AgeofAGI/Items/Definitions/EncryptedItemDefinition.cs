using System;
using System.Linq;
using System.Globalization;

namespace AgeOfAgi.Items.Definitions
{
    internal sealed class EncryptedItemDefinition
    {
        internal string InputItemId { get; }
        internal float Work { get; }
        internal string TaskType { get; }
        internal string OutputItemId { get; }
        internal string[] AdditionalOutputItemIds { get; }
        internal int RequiredSwitchUpgradesMask { get; }

        internal EncryptedItemDefinition(string inputItemId, float work, string taskType, string outputItemId,
            string requiredSwitchUpgrades)
        {
            DefinitionValidation.RequireItemId(inputItemId, nameof(inputItemId), "Encrypted item");
            DefinitionValidation.RequireFinitePositive(work, nameof(work), "work");
            string[] outputs = outputItemId.Split(';');
            foreach (string output in outputs)
                DefinitionValidation.RequireItemId(output, nameof(outputItemId), "Processed item");
            if (!AiTaskTypes.IsValid(taskType)) throw new ArgumentException("Unknown task_type: " + taskType, nameof(taskType));
            if (outputs.Contains(inputItemId) || outputs.Distinct().Count() != outputs.Length)
                throw new ArgumentException("Processed items must be distinct from each other and their source.", nameof(outputItemId));
            InputItemId = inputItemId;
            Work = work;
            TaskType = taskType;
            OutputItemId = outputs[0];
            AdditionalOutputItemIds = outputs.Skip(1).ToArray();
            if (!string.IsNullOrWhiteSpace(requiredSwitchUpgrades))
                foreach (string value in requiredSwitchUpgrades.Split(';'))
                {
                    if (!int.TryParse(value.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out int index) ||
                        index < 0 || index > 3 || (RequiredSwitchUpgradesMask & (1 << index)) != 0)
                        throw new ArgumentException("required_switch_upgrades must contain distinct module indices 0..3 separated by semicolons.", nameof(requiredSwitchUpgrades));
                    RequiredSwitchUpgradesMask |= 1 << index;
                }
        }
    }
}
