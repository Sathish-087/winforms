// Licensed to the .NET Foundation under one or more agreements.
// The .NET Foundation licenses this file to you under the MIT license.

using System.ComponentModel;
using System.ComponentModel.Design;

namespace System.Windows.Forms;

#if NET11_0_OR_GREATER
internal class KioskModeContainerControlConverter : ComponentConverter
{
    public KioskModeContainerControlConverter() : base(typeof(ContainerControl))
    {
    }

    public override StandardValuesCollection GetStandardValues(ITypeDescriptorContext? context)
    {
        if (context?.GetService(typeof(IDesignerHost)) is IDesignerHost { RootComponent: ContainerControl root })
        {
            return new StandardValuesCollection(new object?[] { null, root });
        }

        return base.GetStandardValues(context);
    }
}
#endif
