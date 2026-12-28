// Licensed to the Apache Software Foundation (ASF) under one
// or more contributor license agreements.  See the NOTICE file
// distributed with this work for additional information
// regarding copyright ownership.  The ASF licenses this file
// to you under the Apache License, Version 2.0 (the
// "License"); you may not use this file except in compliance
// with the License.  You may obtain a copy of the License at
//
//   http://www.apache.org/licenses/LICENSE-2.0
//
// Unless required by applicable law or agreed to in writing,
// software distributed under the License is distributed on an
// "AS IS" BASIS, WITHOUT WARRANTIES OR CONDITIONS OF ANY
// KIND, either express or implied.  See the License for the
// specific language governing permissions and limitations
// under the License.

namespace Apache.Luovell.Core.Enums;


public enum DateOnlyConversionMode
{
    /// <summary>
    /// No conversion is applied and DateOnly values are not transformed.
    /// </summary>
    None,

    /// <summary>
    /// Allows conversion from DateTime to DateOnly only if the time component is exactly midnight (00:00:00).
    /// </summary>
    RequireMidnight,

    /// <summary>
    /// Converts DateTime to DateOnly by ignoring the time part completely, assuming the time component is not critical.
    /// </summary>
    IgnoreTimePart
}