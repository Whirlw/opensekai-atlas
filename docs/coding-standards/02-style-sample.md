# 样式样例（完整单体示例）

> 目的：给出一份把所有规范揉在一起的完整 C# 文件，新写脚本时照着它的骨架抄。
> 适用读者：要新建 `.cs` 文件的人。
> 前置条件：读过 [01-principles.md](01-principles.md)。
> 最后更新：2026-11-02

## 概述

下面这份示例由 Unity 官方风格指南整理而来（原作者 Yuumix，命名空间 `Yuumix.OdinToolkits` 是示例工具包的，不影响规范本身）。它同时演示了：命名、字段与属性的写法、特性排列、事件三段式、区域划分、嵌套类型、表达式体。

**不要逐字照搬类型名**，抄的是结构和写法。

## 完整示例

```csharp
using System;
using System.Collections.Generic;
using UnityEngine;

// 示例使用，避免警告提示
// ReSharper disable ConvertToAutoPropertyWithPrivateSetter
// ReSharper disable ConvertToAutoPropertyWhenPossible

#pragma warning disable CS0067 // 示例使用，避免警告提示

namespace Yuumix.OdinToolkits.Core.Editor
{
    public enum Direction
    {
        North,
        South,
        East,
        West
    }

    [Flags]
    public enum AttackModes
    {
        None = 0,
        Melee = 1,
        Ranged = 2,
        Special = 4,
        MeleeAndSpecial = Melee | Special
    }

    public interface IDamageable
    {
        string DamageTypeName { get; }
        float DamageValue { get; }
        bool ApplyDamage(string description, float damage, int numberOfHits);
    }

    public interface IDamageable<in T>
    {
        void Damage(T damageTaken);
    }

    public class OdinToolkitsCodeStyleExample : MonoBehaviour
    {
        const int MAX_COUNT = 100;
        static int _sharedCount;

        #region Serialized Fields

        [SerializeField]
        bool isPlayerDead;

        [SerializeField]
        PlayerStats stats;

        [Tooltip("单个特性独占一行，提升可读性")]
        [SerializeField]
        float anotherStat;

        #endregion

        // 私有字段:下划线前缀+驼峰命名法
        int _elapsedTimeInDays;
        int _maxHealth;

        public int MaxHealthReadOnly => _maxHealth;

        // 读写属性:完整get/set实现
        public int MaxHealth
        {
            get => _maxHealth;
            set => _maxHealth = value;
        }

        // 私有set属性:控制外部修改权限
        public int Health { get; private set; }

        // 自动属性:带默认值初始化
        public string DescriptionName { get; set; } = "Fireball";

        // 单语句方法:简化为表达式体
        public void SetMaxHealth(int newMaxValue) => _maxHealth = newMaxValue;

        // 事件声明:优先使用Action/Func泛型委托
        public event Action OpeningDoor;
        public event Action DoorOpened;
        public event Action<int> PointsScored;
        public event Action<CustomEventArgs> ThingHappened;

        // 事件触发方法:Raise+事件名前缀，空值检查后触发
        public void RaiseDoorOpened()
        {
            DoorOpened?.Invoke();
        }

        public void RaisePointsScored(int points)
        {
            PointsScored?.Invoke(points);
        }

        // 事件订阅方法:订阅者类名_事件触发方法名
        public void OdinToolkitsCodeStyleExample_OnDoorOpened()
        {
            Debug.Log("订阅了 OnDoorOpened 事件的方法被调用");
        }

        // 多参数方法:参数含义清晰，避免模糊命名
        public void SetInitialPosition(float x, float y, float z)
        {
            transform.position = new Vector3(x, y, z);
        }

        // 布尔返回值方法:表达式体简化，命名体现判断语义
        public bool IsNewPosition(Vector3 newPosition) => transform.position == newPosition;

        // 代码格式示例:结构清晰，嵌套层级不超过3层
        void FormatExamples(int someExpression)
        {
            var powerUps = new List<PlayerStats>();
            var dict = new Dictionary<string, List<GameObject>>();

            switch (someExpression)
            {
                case 0:
                    // 业务逻辑注释
                    break;
                case 1:
                    // 业务逻辑注释
                    break;
                case 2:
                    // 业务逻辑注释
                    break;
            }

            for (var i = 0; i < 100; i++)
            {
                DoSomething(i);
            }

            for (var i = 0; i < 10; i++)
            {
                for (var j = 0; j < 10; j++)
                {
                    DoSomething(j);
                }
            }
        }

        void DoSomething(int x) { }

        #region Nested type

        // 事件参数结构体:参数较多时用结构体整合
        public struct CustomEventArgs
        {
            public int ObjectID { get; }
            public Color Color { get; }

            public CustomEventArgs(int objectId, Color color)
            {
                ObjectID = objectId;
                Color = color;
            }
        }

        #endregion
    }

    [Serializable]
    public struct PlayerStats
    {
        public int movementSpeed;
        public int hitPoints;
        public bool hasHealthPotion;
    }
}
```

## 逐段导读

示例里各处写法的细则分别在：命名（常量、`_` 前缀字段、属性、布尔方法、参数名）见 [03](03-naming.md)，事件的声明、触发、订阅和参数打包见 [04](04-events.md)，特性换行、序列化字段和末尾 `PlayerStats` 的 public 字段例外见 [05](05-attributes-serialization.md#例外纯数据结构体)，区域划分见 [06](06-regions-editorconfig.md)，嵌套层级见 [08](08-code-smells.md)。只有一条规则在本文：单语句方法用表达式体。

## 一处按意图更正

原文有一处笔误，按"示例要能直接抄"的目标做了最小更正，其余一字未改：

```csharp
// 原文：注释写"私有 set 属性"，代码却是私有 get + 公开 set（外部能写不能读，正好反了）
public int Health { private get; set; }

// 本文：改为私有 set，与注释一致
public int Health { get; private set; }
```

## 相关文档

- [命名规范](03-naming.md)
- [事件规范](04-events.md)
- [特性与序列化](05-attributes-serialization.md)
- [区域与 .editorconfig](06-regions-editorconfig.md)
