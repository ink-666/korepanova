#nullable disable
using System;
using System.Diagnostics;

namespace LinkedListsLab
{
    // Узел однонаправленного списка: число и ссылка на след. узел
    class SNode
    {
        public int Value;
        public SNode Next;
    }

    // Узел двунаправленного списка: число и две ссылки на след. и пред. узлы
    class DNode
    {
        public int Value;
        public DNode Next;
        public DNode Prev;
    }

    // Однонаправленный список: хранится только голова
    class SinglyList
    {
        public SNode Head;

        public void AddFirst(int value)
        {
            SNode node = new SNode();
            node.Value = value;
            node.Next = Head;
            Head = node;
        }

        public void RemoveFirst()
        {
            Head = Head.Next;
        }

        public void AddLast(int value)
        {
            SNode node = new SNode();
            node.Value = value;
            SNode current = Head;
            while (current.Next != null)   // ссылки на конец нет, идём по всему списку
                current = current.Next;
            current.Next = node;
        }
    }

    // Двунаправленный список: хранятся голова и хвост
    class DoublyList
    {
        public DNode Head;
        public DNode Tail;

        public void AddFirst(int value)
        {
            DNode node = new DNode();
            node.Value = value;
            node.Next = Head;
            if (Head != null)
                Head.Prev = node;
            else
                Tail = node;
            Head = node;
        }

        public void RemoveFirst()
        {
            Head = Head.Next;
            if (Head != null)
                Head.Prev = null;
            else
                Tail = null;
        }

        public void AddLast(int value)
        {
            DNode node = new DNode();
            node.Value = value;
            node.Prev = Tail;
            Tail.Next = node;              // ссылка на конец есть, список не обходим
            Tail = node;
        }
    }

    internal class Program
    {
        // Выполняет операцию repeats раз и возвращает среднее время одного выполнения, нс
        static double Measure(Action operation, int repeats)
        {
            Stopwatch timer = Stopwatch.StartNew();
            for (int i = 0; i < repeats; i++)
                operation();
            timer.Stop();
            return timer.Elapsed.TotalMilliseconds * 1000000 / repeats;
        }

        static void Main()
        {
            Console.OutputEncoding = System.Text.Encoding.UTF8;
            Random random = new Random();

            // 1. Создаём два контейнера
            SinglyList singly = new SinglyList();
            DoublyList doubly = new DoublyList();

            // 2. Заполняем случайными числами от 0 до 1000 (1 000 000 элементов)
            for (int i = 0; i < 1000000; i++)
            {
                singly.AddFirst(random.Next(0, 1001));
                doubly.AddFirst(random.Next(0, 1001));
            }
            Console.WriteLine("Списки заполнены: по 1 000 000 элементов");

            // 3. Измеряем среднее время операций
            // Вставка в конец односвязного списка медленная, поэтому повторов меньше
            int fast = 100000;
            int slow = 100;

            double s1 = Measure(() => singly.AddFirst(random.Next(0, 1001)), fast);
            double s2 = Measure(() => singly.RemoveFirst(), fast);
            double s3 = Measure(() => singly.AddLast(random.Next(0, 1001)), slow);

            double d1 = Measure(() => doubly.AddFirst(random.Next(0, 1001)), fast);
            double d2 = Measure(() => doubly.RemoveFirst(), fast);
            double d3 = Measure(() => doubly.AddLast(random.Next(0, 1001)), fast);

            Console.WriteLine();
            Console.WriteLine("Среднее время операции, нс");
            Console.WriteLine("{0,-27}{1,16}{2,16}", "Операция", "Односвязный", "Двусвязный");
            Console.WriteLine("{0,-27}{1,16:F1}{2,16:F1}", "Вставка в начало", s1, d1);
            Console.WriteLine("{0,-27}{1,16:F1}{2,16:F1}", "Удаление первого элемента", s2, d2);
            Console.WriteLine("{0,-27}{1,16:F1}{2,16:F1}", "Вставка в конец", s3, d3);

            Console.WriteLine();
            Console.WriteLine("Нажмите любую клавишу для выхода...");
            Console.ReadKey();
        }
    }
}