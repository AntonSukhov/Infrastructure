using System;
using System.Threading.Tasks;
using Infrastructure.Foundation.Bindings;

namespace Infrastructure.Mvvm.ViewModels
{
    /// <summary>
    /// Базовая модель представления с индикацией загрузки.
    /// </summary>
    /// <remarks>
    /// Используется для запуска тяжёлых операций в фоновом потоке без блокировки интерфейса.
    /// </remarks>
    public class LoadingViewModelBase: NotifyPropertyChangedValueStoreBase
    {
        /// <summary>
        /// Получает или задает признак выполнения долгой операции.
        /// </summary>
        /// <value>Признак выполнения долгой операции.</value>
        public bool IsLoading
        {
            get => GetValue<bool>();
            set => SetValue(value);        
        }

        /// <summary>
        /// Запускает операцию в фоновом потоке без блокировки интерфейса.
        /// </summary>
        /// <typeparam name="T">Тип результата фоновой операции.</typeparam>
        /// <param name="backgroundWork">Фоновая операция, выполняемая в отдельном потоке.</param>
        /// <param name="onCompleted">Действие с результатом на главном потоке.</param>
        protected async void RunWithLoading<T>(
            Func<T> backgroundWork,
            Action<T> onCompleted)
        {
            IsLoading = true;

            try
            {
                var result = await Task.Run(backgroundWork);
                onCompleted(result);
            }
            finally
            {
                IsLoading = false;
            }
        }
    }
}
