using CommunityToolkit.Mvvm.ComponentModel;
using System;
using System.ComponentModel;
using System.Linq.Expressions;
using System.Reactive.Linq;

namespace WinUIModToggler.UI.Extensions;

public static class ObservableObjectExtensions
{
    public static IObservable<TProperty> ObserveProperty<TSource, TProperty>(
        this TSource source,
        Expression<Func<TSource, TProperty>> propertyExpression)
        where TSource : ObservableObject
    {
        if (source is null)
            throw new ArgumentNullException(nameof(source));

        if (propertyExpression is null)
            throw new ArgumentNullException(nameof(propertyExpression));

        if (propertyExpression.Body is not MemberExpression memberExpression ||
            memberExpression.Member is not System.Reflection.PropertyInfo propertyInfo)
        {
            throw new ArgumentException(
                "Expression must reference a property.",
                nameof(propertyExpression));
        }

        string propertyName = propertyInfo.Name;

        var getter = propertyExpression.Compile();

        return Observable
            .FromEventPattern<PropertyChangedEventHandler, PropertyChangedEventArgs>(
                handler => source.PropertyChanged += handler,
                handler => source.PropertyChanged -= handler)
            .Where(e =>
                e.EventArgs.PropertyName is null ||
                e.EventArgs.PropertyName == propertyName)
            .Select(_ => getter(source))
            .StartWith(getter(source))
            .DistinctUntilChanged();
    }
}