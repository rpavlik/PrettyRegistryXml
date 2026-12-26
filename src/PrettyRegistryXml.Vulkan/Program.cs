// Copyright 2021-2022 Collabora, Ltd
//
// SPDX-License-Identifier: MIT

using System;
using System.IO;
using System.Xml;

using PrettyRegistryXml.Core;

namespace PrettyRegistryXml.Vulkan
{

    sealed class Program
    {

        static void Run(Options options)
        {
            Console.WriteLine("Configuration:");
            Console.WriteLine(options.ToString());

            var formatter = new XmlFormatter(options);
            Console.WriteLine($"Formatting registry {options.InputFile} -> {options.ActualOutputFile}");
            RegistryProcessor.ProcessFile(formatter, options.InputFile, options.ActualOutputFile);
        }

        static int Main(string[] args)
        {
            var options = Options.Parse(args);
            if (string.IsNullOrEmpty(options.InputFile))
            {
                Console.WriteLine("Usage: PrettyRegistryXml.Vulkan <input> [<output>] [--wrap-extensions=true/false] ...");
                return 0;
            }

            try
            {
                Run(options);
                return 0;
            }
            catch (Exception ex) when (ex is ArgumentException || ex is IOException || ex is XmlException || ex is InvalidOperationException)
            {
                Console.Error.WriteLine($"Error: {ex.Message}");
                return 1;
            }
        }
    }
}
