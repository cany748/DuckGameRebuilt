using System;
using System.Collections.Generic;
using System.Reflection;

namespace AddedContent.Firebreak
{
    public static partial class Marker
    {
        [AttributeUsage(AttributeTargets.Method)]
        public class UpdateContextAttribute : MarkerAttribute
        {
            public static List<UpdateContextAttribute> All = new();

            // A delegate, not MethodInfo.Invoke: this runs every frame, and reflection stubs are
            // dynamic methods, which AOT platforms can only interpret.
            private Action _invoke;

            public void Invoke() => _invoke();

            protected override void Implement()
            {
                _invoke = (Action)Delegate.CreateDelegate(typeof(Action), (MethodInfo)Member);
                All.Add(this);
            }
        }
    }
}