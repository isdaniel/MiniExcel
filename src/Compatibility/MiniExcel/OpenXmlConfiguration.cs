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

// ReSharper disable once CheckNamespace
namespace MiniExcelLibs.OpenXml;

[Obsolete("This compatibility type will be removed in a future release. Use Apache.Luovell.OpenXml.OpenXmlConfiguration instead.")]
public sealed class OpenXmlConfiguration : Apache.Luovell.OpenXml.OpenXmlConfiguration, Apache.Luovell.IConfiguration
{
    public OpenXmlConfiguration()
    {
        // Needs assignment inside the constructor so that it also assigns the base property through the forwarding setter,
        // so that the facade object and the original object are kept in sync from the start. 
        StyleOptions = new OpenXmlStyleOptions();
    }

    public new OpenXmlStyleOptions StyleOptions
    {
        get;
        set
        {
            field = value;
            base.StyleOptions = value;
        }
    }

    public new TableStyles TableStyles
    {
        get => base.TableStyles switch
        {
            Apache.Luovell.OpenXml.TableStyles.Default => TableStyles.Default,
            _ => TableStyles.None
        };
        set => base.TableStyles = value switch
        {
            TableStyles.Default => Apache.Luovell.OpenXml.TableStyles.Default,
            _ => Apache.Luovell.OpenXml.TableStyles.None
        };
    }
}

[Obsolete("This compatibility type will be removed in a future release. Use Apache.Luovell.OpenXml.Styles.OpenXmlStyleOptions instead.")]
public sealed class OpenXmlStyleOptions : Apache.Luovell.OpenXml.Styles.OpenXmlStyleOptions
{
    public new OpenXmlHeaderStyle? HeaderStyle
    {
        get;
        set
        {
            field = value;
            base.HeaderStyle = value;
        }
    }

    public new HorizontalCellAlignment HorizontalAlignment
    {
        get => base.HorizontalAlignment switch
        {
            Apache.Luovell.Core.Enums.HorizontalCellAlignment.Right => HorizontalCellAlignment.Right,
            Apache.Luovell.Core.Enums.HorizontalCellAlignment.Center => HorizontalCellAlignment.Center,
            _ => HorizontalCellAlignment.Left
        };
        set => base.HorizontalAlignment = value switch
        {
            HorizontalCellAlignment.Right => Apache.Luovell.Core.Enums.HorizontalCellAlignment.Right,
            HorizontalCellAlignment.Center => Apache.Luovell.Core.Enums.HorizontalCellAlignment.Center,
            _ => Apache.Luovell.Core.Enums.HorizontalCellAlignment.Left
        };
    }

    public new VerticalCellAlignment VerticalAlignment
    {
        get => base.VerticalAlignment switch
        {
            Apache.Luovell.Core.Enums.VerticalCellAlignment.Top => VerticalCellAlignment.Top,
            Apache.Luovell.Core.Enums.VerticalCellAlignment.Center => VerticalCellAlignment.Center,
            _ => VerticalCellAlignment.Bottom
        };
        set => base.VerticalAlignment = value switch
        {
            VerticalCellAlignment.Top => Apache.Luovell.Core.Enums.VerticalCellAlignment.Top,
            VerticalCellAlignment.Center => Apache.Luovell.Core.Enums.VerticalCellAlignment.Center,
            _ => Apache.Luovell.Core.Enums.VerticalCellAlignment.Bottom
        };
    }
}

[Obsolete("This compatibility type will be removed in a future release. Use Apache.Luovell.OpenXml.Styles.OpenXmlHeaderStyle instead.")]
public sealed class OpenXmlHeaderStyle : Apache.Luovell.OpenXml.Styles.OpenXmlHeaderStyle
{
    public new HorizontalCellAlignment HorizontalAlignment
    {
        get => base.HorizontalAlignment switch
        {
            Apache.Luovell.Core.Enums.HorizontalCellAlignment.Right => HorizontalCellAlignment.Right,
            Apache.Luovell.Core.Enums.HorizontalCellAlignment.Center => HorizontalCellAlignment.Center,
            _ => HorizontalCellAlignment.Left
        };
        set => base.HorizontalAlignment = value switch
        {
            HorizontalCellAlignment.Right => Apache.Luovell.Core.Enums.HorizontalCellAlignment.Right,
            HorizontalCellAlignment.Center => Apache.Luovell.Core.Enums.HorizontalCellAlignment.Center,
            _ => Apache.Luovell.Core.Enums.HorizontalCellAlignment.Left
        };
    }

    public new VerticalCellAlignment VerticalAlignment
    {
        get => base.VerticalAlignment switch
        {
            Apache.Luovell.Core.Enums.VerticalCellAlignment.Top => VerticalCellAlignment.Top,
            Apache.Luovell.Core.Enums.VerticalCellAlignment.Center => VerticalCellAlignment.Center,
            _ => VerticalCellAlignment.Bottom
        };
        set => base.VerticalAlignment = value switch
        {
            VerticalCellAlignment.Top => Apache.Luovell.Core.Enums.VerticalCellAlignment.Top,
            VerticalCellAlignment.Center => Apache.Luovell.Core.Enums.VerticalCellAlignment.Center,
            _ => Apache.Luovell.Core.Enums.VerticalCellAlignment.Bottom
        };
    }
}

[Obsolete("This compatibility enum will be removed in a future release. Use Apache.Luovell.OpenXml.TableStyles instead.")]
public enum TableStyles { None, Default }

[Obsolete("This compatibility enum will be removed in a future release. Use Apache.Luovell.Core.Enums.HorizontalCellAlignment instead.")]
public enum HorizontalCellAlignment { Left, Center, Right }

[Obsolete("This compatibility enum will be removed in a future release. Use Apache.Luovell.Core.Enums.VerticalCellAlignment instead.")]
public enum VerticalCellAlignment { Bottom, Center, Top }
