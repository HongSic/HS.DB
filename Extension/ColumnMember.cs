using System;
using System.Reflection;

namespace HS.Database.Extension
{
    /// <summary>열로 쓰는 멤버 하나 (속성 또는 필드) 를 같은 모양으로 다룬다.</summary>
    public sealed class ColumnMember
    {
        readonly PropertyInfo property;
        readonly FieldInfo field;
        public ColumnMember(PropertyInfo Property) { property = Property; }
        public ColumnMember(FieldInfo Field) { field = Field; }

        public MemberInfo Member { get { return (MemberInfo)property ?? field; } }
        public string Name { get { return Member.Name; } }
        public Type Type { get { return property != null ? property.PropertyType : field.FieldType; } }

        public object[] GetCustomAttributes(Type AttributeType, bool Inherit) { return Member.GetCustomAttributes(AttributeType, Inherit); }
        public object GetValue(object Instance) { return property != null ? property.GetValue(Instance, null) : field.GetValue(Instance); }
        public void SetValue(object Instance, object Value)
        {
            if (property != null) property.SetValue(Instance, Value, null);
            else field.SetValue(Instance, Value);
        }

        public static implicit operator ColumnMember(PropertyInfo Property) { return Property == null ? null : new ColumnMember(Property); }
        public static implicit operator ColumnMember(FieldInfo Field) { return Field == null ? null : new ColumnMember(Field); }
    }
}
