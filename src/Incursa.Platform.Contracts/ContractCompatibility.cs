// Copyright (c) Incursa
//
// Licensed under the Apache License, Version 2.0 (the "License");
// you may not use this file except in compliance with the License.
// You may obtain a copy of the License at
//
//     http://www.apache.org/licenses/LICENSE-2.0
//
// Unless required by applicable law or agreed to in writing, software
// distributed under the License is distributed on an "AS IS" BASIS,
// WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
// See the License for the specific language governing permissions and
// limitations under the License.

namespace Incursa.Platform.Contracts;

/// <summary>Evaluates producer contract descriptors against consumer support declarations.</summary>
public static class ContractCompatibility
{
    /// <summary>Evaluates whether a producer contract is accepted by a consumer.</summary>
    /// <param name="producer">Contract produced by a component.</param>
    /// <param name="consumer">Contract versions accepted by a consumer.</param>
    /// <returns>A stable compatibility result.</returns>
    public static ContractCompatibilityResult Evaluate(ContractDescriptor producer, ContractSupport consumer)
    {
        if (producer.Id != consumer.Id)
        {
            return new ContractCompatibilityResult(ContractCompatibilityCode.ContractIdMismatch);
        }

        if (consumer.Versions.Contains(producer.Version))
        {
            return new ContractCompatibilityResult(ContractCompatibilityCode.Compatible);
        }

        if (consumer.Versions.Minimum is { } minimum)
        {
            var comparison = producer.Version.CompareTo(minimum);
            if (comparison < 0 || (comparison == 0 && !consumer.Versions.IncludeMinimum))
            {
                return new ContractCompatibilityResult(ContractCompatibilityCode.ProducerBelowMinimum);
            }
        }

        return new ContractCompatibilityResult(ContractCompatibilityCode.ProducerAboveMaximum);
    }
}
