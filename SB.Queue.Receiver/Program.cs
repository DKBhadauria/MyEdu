using Azure.Messaging.ServiceBus;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Threading.Tasks;

////References: https://docs.microsoft.com/en-us/azure/service-bus-messaging/service-bus-dotnet-get-started-with-queues
///
namespace SB.Queue.Receiver
{
    #region Oops concept: Inheritance
    class ClassA
    {
        public ClassA()
        {
            Console.WriteLine("A");
        }
        public virtual void print()
            { Console.WriteLine("print-A"); }
    }
    class ClassB : ClassA
    {
        public ClassB()
        {
            Console.WriteLine("B");
        }
        public new void print()
        { Console.WriteLine("print-B"); }       // 'new' hide this implementation, base class method will be called::  print-A

        //public override void print()
        //{ Console.WriteLine("print-B"); }      // 'override' override the base class method, child class method will be called::  print-B
    }
    #endregion


    class Program
    {
        #region SB code
        // Service Bus namespace connection string
        static string connectionString = "Endpoint=sb://sb-namespace-free.servicebus.windows.net/;SharedAccessKeyName=RootManageSharedAccessKey;SharedAccessKey=WZp9HgTznQoz92Pmt3LSbv/Wq6fjrMuwx54b4rts1Ok=";

        // name of Service Bus queue
        static string queueName = "sb-myqueue-free";

        // the client that owns the connection and can be used to create senders and receivers
        static ServiceBusClient client;

        // the processor that reads and processes messages from the queue
        static ServiceBusProcessor processor;
        #endregion

        #region Stack: Check balanced brackets

        //Check balanced brackets
        static bool CheckStack()
        {
            Stack<char> stack = new Stack<char>();
            string input = "{[()]}";
           
            foreach (char c in input)
            {
                if (c == '{' || c == '[' || c == '(')
                {
                    stack.Push(c);
                }
                else if (c == '}' || c == ']' || c == ')')
                {
                    if (stack.Count == 0)
                        return false;
                    var top = stack.Pop();

                    if (c == '}' && top != '}')
                        return false;
                    if (c == ']' && top != ']')
                        return false;
                    if (c == ')' && top != ')')
                        return false;
                }
            }
            return stack.Count == 0;
        }
        #endregion

        #region AlternateCase
        static string AlternateCase(string input)
        {
            char[] chars = input.ToCharArray();
            bool uppercase = true;

            for (int i = 0; i < chars.Length; i++)
            {
                if (char.IsLetter(chars[i]))
                {
                    if (uppercase)
                        chars[i] = char.ToUpperInvariant(chars[i]);
                    else
                        chars[i] = char.ToLowerInvariant(chars[i]);

                    uppercase = !uppercase;
                }
            }

            return new string(chars);
        }
        #endregion
        static async Task Main(string[] args)
        {
            int a12 = 10;
            int b12 = 3;
            decimal c12 = (decimal)a12 / b12;
            decimal x12 = a12 / b12;
            int y12 = 0;

            #region second largest No.
            int[] nums = { 10, 25, 3, 90, 42 };
            int largest = nums[0];
            int secLargest = nums[0];
            foreach(var n in nums)
            {
                if(n > largest)
                {
                    secLargest = largest;
                    largest = n;
                }
                else if(n > secLargest && n != largest)
                {
                    secLargest = n;
                }
            }

            Console.WriteLine("Second largest No: "+ secLargest);
           
            #endregion

            #region Oops concept: Inheritance
            ClassA a = new ClassA();
            ClassA a1 = new ClassB();
            ClassB b = new ClassB();
           // ClassB b1 =new ClassA();  // not possible

            a.print();  //print-A
            a1.print();  //in case of override:  print-B          //in case of new : print-A
            b.print();  //print-B
          
            #endregion


            AlternateCase("there is a House");
            CheckStack();


            int[] numb = { 1, 2, 3, 2, 4, 5, 1 };
            var duplicates = numb
                .GroupBy(x => x)
                .Where(g => g.Count() > 1)
                .Select(g => g.Key);

            Console.WriteLine(string.Join(", ", duplicates));




            int[] numbers = { 2, 11, 7, 15 };
            int target = 9;

            HashSet<int> seen = new HashSet<int>();

            foreach (int number in numbers)
            {
                int required = target - number;

                if (seen.Contains(required))
                {
                    Console.WriteLine(
                        $"{required}, {number}");

                    break;
                }
                seen.Add(number);
            }







            Console.WriteLine("The new array is: ");



            // Create the client object that will be used to create sender and receiver objects
            client = new ServiceBusClient(connectionString);

            // create a processor that we can use to process the messages
            processor = client.CreateProcessor(queueName, new ServiceBusProcessorOptions());

            try
            {
                // add handler to process messages
                processor.ProcessMessageAsync += MessageHandler;

                // add handler to process any errors
                processor.ProcessErrorAsync += ErrorHandler;

                // start processing 
                await processor.StartProcessingAsync();

                Console.WriteLine("Wait for a minute and then press any key to end the processing");
                Console.ReadKey();

                // stop processing 
                Console.WriteLine("\nStopping the receiver...");
                await processor.StopProcessingAsync();
                Console.WriteLine("Stopped receiving messages");
            }
            finally
            {
                // Calling DisposeAsync on client types is required to ensure that network
                // resources and other unmanaged objects are properly cleaned up.
                await processor.DisposeAsync();
                await client.DisposeAsync();
            }
        }

        // Longest Substring with At Most K Distinct Characters
        public static (int Length, string SubString) LongestWithKDistinct(string s, int k)
        {
            if (string.IsNullOrEmpty(s) || k <= 0)
                return (0, string.Empty);

            var freq=new Dictionary<char, int>();
            int left = 0;


            return (0, string.Empty);
        }


        // Handle received messages
        static async Task MessageHandler(ProcessMessageEventArgs args)
        {
            string body = args.Message.Body.ToString();
            Console.WriteLine($"Received:: {body}");

            // complete the message. message is deleted from the queue. 
            await args.CompleteMessageAsync(args.Message);
        }

        // handle any errors when receiving messages
        static Task ErrorHandler(ProcessErrorEventArgs args)
        {
            Console.WriteLine(args.Exception.ToString());
            return Task.CompletedTask;
        }
    }
}
