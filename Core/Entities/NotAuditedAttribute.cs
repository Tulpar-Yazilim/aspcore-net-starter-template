using System;

namespace Core.Entities;

/// <summary>The audit log records that this property changed, but not its values. Use it for secrets.</summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class NotAuditedAttribute : Attribute;
