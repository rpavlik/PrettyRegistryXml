// Copyright 2026 Google LLC
//
// SPDX-License-Identifier: MIT

#nullable enable

using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime;
using System.Runtime.ExceptionServices;
using System.Threading.Tasks;
using System.Xml.Linq;

namespace PrettyRegistryXml.Core
{
    /// <summary>
    /// Utilities for formatting single XML files or recursively formatting directories of XML files.
    /// </summary>
    public static class RegistryProcessor
    {
        private static readonly StringComparison PathComparison =
            OperatingSystem.IsWindows() || OperatingSystem.IsMacOS()
                ? StringComparison.OrdinalIgnoreCase
                : StringComparison.Ordinal;

        private static readonly StringComparer PathComparer =
            OperatingSystem.IsWindows() || OperatingSystem.IsMacOS()
                ? StringComparer.OrdinalIgnoreCase
                : StringComparer.Ordinal;

        /// <summary>
        /// Format a single XML file and write the result to <paramref name="outputFile"/>.
        /// </summary>
        /// <remarks>
        /// When <paramref name="outputFile"/> resolves to the same file as <paramref name="inputFile"/>,
        /// the file is replaced in-place after parsing and formatting succeed.
        /// </remarks>
        /// <param name="formatter">The formatter policy to apply.</param>
        /// <param name="inputFile">Path to the input XML file.</param>
        /// <param name="outputFile">Path to write the formatted XML file.</param>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="formatter"/> is null.</exception>
        /// <exception cref="ArgumentException">Thrown when <paramref name="inputFile"/> or <paramref name="outputFile"/> is empty, or when <paramref name="outputFile"/> is an existing directory.</exception>
        /// <exception cref="FileNotFoundException">Thrown when <paramref name="inputFile"/> does not exist.</exception>
        public static void ProcessFile(XmlFormatterBase formatter, string inputFile, string outputFile)
        {
            ArgumentNullException.ThrowIfNull(formatter, nameof(formatter));
            if (string.IsNullOrEmpty(inputFile))
            {
                throw new ArgumentException("Input file path must not be null or empty.", nameof(inputFile));
            }
            if (string.IsNullOrEmpty(outputFile))
            {
                throw new ArgumentException("Output file path must not be null or empty.", nameof(outputFile));
            }
            if (!File.Exists(inputFile))
            {
                throw new FileNotFoundException($"Input file not found: {inputFile}", inputFile);
            }
            if (Directory.Exists(outputFile))
            {
                throw new ArgumentException(
                    $"Output path '{outputFile}' is an existing directory, but input path '{inputFile}' is a file.",
                    nameof(outputFile));
            }

            var roundtripper = XmlRoundtripper.ParseAndLoad(inputFile, out XDocument document);
            var result = formatter.Process(document);

            string? parentDir = Path.GetDirectoryName(outputFile);
            if (!string.IsNullOrEmpty(parentDir))
            {
                Directory.CreateDirectory(parentDir);
            }

            using var outStream = new FileStream(outputFile, FileMode.Create, FileAccess.Write);
            roundtripper.Write(result, outStream);
        }

        /// <summary>
        /// Recursively format all <c>*.xml</c> files under <paramref name="inputDirectory"/>,
        /// recreating the relative directory tree and filenames under <paramref name="outputDirectory"/>.
        /// </summary>
        /// <remarks>
        /// If <paramref name="outputDirectory"/> refers to the same directory as <paramref name="inputDirectory"/>,
        /// files are replaced in-place. If <paramref name="outputDirectory"/> is a subdirectory of
        /// <paramref name="inputDirectory"/>, any files already inside <paramref name="outputDirectory"/> are skipped.
        /// Files are formatted in parallel by default because <see cref="XmlFormatterBase"/> implementations are stateless
        /// across <see cref="XmlFormatterBase.Process(XDocument)"/> calls.
        /// </remarks>
        /// <param name="formatter">The formatter policy to apply.</param>
        /// <param name="inputDirectory">Root directory to search recursively for <c>*.xml</c> files.</param>
        /// <param name="outputDirectory">Destination root directory for formatted files.</param>
        /// <param name="onFileProcessed">Optional callback invoked after each file is written, receiving <c>(inputFile, outputFile)</c>. May be invoked from multiple threads when <paramref name="parallel"/> is true.</param>
        /// <param name="parallel">Whether to process multiple files in parallel across CPU cores.</param>
        /// <returns>The number of XML files processed.</returns>
        /// <exception cref="ArgumentNullException">Thrown when <paramref name="formatter"/> is null.</exception>
        /// <exception cref="ArgumentException">Thrown when paths are empty, or when <paramref name="outputDirectory"/> is an existing file.</exception>
        /// <exception cref="DirectoryNotFoundException">Thrown when <paramref name="inputDirectory"/> does not exist.</exception>
        public static int ProcessDirectory(
            XmlFormatterBase formatter,
            string inputDirectory,
            string outputDirectory,
            Action<string, string>? onFileProcessed = null,
            bool parallel = true)
        {
            ArgumentNullException.ThrowIfNull(formatter, nameof(formatter));
            if (string.IsNullOrEmpty(inputDirectory))
            {
                throw new ArgumentException("Input directory path must not be null or empty.", nameof(inputDirectory));
            }
            if (string.IsNullOrEmpty(outputDirectory))
            {
                throw new ArgumentException("Output directory path must not be null or empty.", nameof(outputDirectory));
            }
            if (!Directory.Exists(inputDirectory))
            {
                throw new DirectoryNotFoundException($"Input directory not found: {inputDirectory}");
            }
            if (File.Exists(outputDirectory))
            {
                throw new ArgumentException(
                    $"Output path '{outputDirectory}' is an existing file, but input path '{inputDirectory}' is a directory.",
                    nameof(outputDirectory));
            }

            string fullInputDir = Path.TrimEndingDirectorySeparator(Path.GetFullPath(inputDirectory));
            string fullOutputDir = Path.TrimEndingDirectorySeparator(Path.GetFullPath(outputDirectory));

            bool isSameDirectory = string.Equals(fullInputDir, fullOutputDir, PathComparison);
            string inputDirPrefix = EnsureTrailingSeparator(fullInputDir);
            string outputDirPrefix = EnsureTrailingSeparator(fullOutputDir);
            bool outputIsSubdirectoryOfInput = !isSameDirectory
                && fullOutputDir.StartsWith(inputDirPrefix, PathComparison);

            var enumerationOptions = new EnumerationOptions
            {
                RecurseSubdirectories = true,
                MatchCasing = MatchCasing.CaseInsensitive,
            };

            var inputFiles = new List<string>();
            foreach (string file in Directory.EnumerateFiles(fullInputDir, "*.xml", enumerationOptions))
            {
                if (outputIsSubdirectoryOfInput && file.StartsWith(outputDirPrefix, PathComparison))
                {
                    continue;
                }
                inputFiles.Add(file);
            }

            inputFiles.Sort(StringComparer.Ordinal);

            if (inputFiles.Count == 0)
            {
                if (!isSameDirectory)
                {
                    Directory.CreateDirectory(fullOutputDir);
                }
                return 0;
            }

            var filePairs = new List<(string InputFile, string OutputFile)>(inputFiles.Count);
            var dirsToCreate = new HashSet<string>(PathComparer);

            foreach (string inputFile in inputFiles)
            {
                string relativePath = Path.GetRelativePath(fullInputDir, inputFile);
                string outputFile = Path.Combine(fullOutputDir, relativePath);
                filePairs.Add((inputFile, outputFile));

                if (!isSameDirectory)
                {
                    string? parentDir = Path.GetDirectoryName(outputFile);
                    if (!string.IsNullOrEmpty(parentDir) && dirsToCreate.Add(parentDir))
                    {
                        Directory.CreateDirectory(parentDir);
                    }
                }
            }

            void FormatPair((string InputFile, string OutputFile) pair)
            {
                try
                {
                    var roundtripper = XmlRoundtripper.ParseAndLoad(pair.InputFile, out XDocument document);
                    var result = formatter.Process(document);
                    using var outStream = new FileStream(pair.OutputFile, FileMode.Create, FileAccess.Write);
                    roundtripper.Write(result, outStream);
                    onFileProcessed?.Invoke(pair.InputFile, pair.OutputFile);
                }
                catch (Exception ex)
                {
                    throw new InvalidOperationException(
                        $"Error processing '{pair.InputFile}': {ex.Message}",
                        ex);
                }
            }

            if (parallel && filePairs.Count > 1)
            {
                // Cap concurrency on high-core-count machines under Workstation GC, where
                // excessive threads contend on the single Gen0 GC heap and degrade throughput.
                int maxParallelism = Math.Min(
                    Environment.ProcessorCount,
                    GCSettings.IsServerGC ? 16 : 8);
                var parallelOptions = new ParallelOptions
                {
                    MaxDegreeOfParallelism = Math.Max(1, maxParallelism),
                };

                try
                {
                    Parallel.ForEach(filePairs, parallelOptions, FormatPair);
                }
                catch (AggregateException ex)
                {
                    var flattened = ex.Flatten();
                    if (flattened.InnerExceptions.Count == 1)
                    {
                        ExceptionDispatchInfo.Capture(flattened.InnerExceptions[0]).Throw();
                    }
                    throw flattened;
                }
            }
            else
            {
                foreach (var pair in filePairs)
                {
                    FormatPair(pair);
                }
            }

            return filePairs.Count;
        }

        /// <summary>
        /// Process either a single XML file or a directory of XML files recursively, depending on
        /// whether <paramref name="inputPath"/> is a file or directory.
        /// </summary>
        /// <param name="formatter">The formatter policy to apply.</param>
        /// <param name="inputPath">Path to an XML file or a directory containing XML files.</param>
        /// <param name="outputPath">Optional output file or directory path. Defaults to <paramref name="inputPath"/> (in-place).</param>
        /// <param name="onFileProcessed">Optional callback invoked after each file is written.</param>
        /// <param name="parallel">Whether to process directory files in parallel.</param>
        /// <returns>The number of XML files processed.</returns>
        public static int ProcessPath(
            XmlFormatterBase formatter,
            string inputPath,
            string? outputPath = null,
            Action<string, string>? onFileProcessed = null,
            bool parallel = true)
        {
            if (string.IsNullOrEmpty(inputPath))
            {
                throw new ArgumentException("Input path must not be null or empty.", nameof(inputPath));
            }

            string actualOutputPath = string.IsNullOrEmpty(outputPath) ? inputPath : outputPath;

            if (Directory.Exists(inputPath))
            {
                return ProcessDirectory(formatter, inputPath, actualOutputPath, onFileProcessed, parallel);
            }

            if (File.Exists(inputPath))
            {
                ProcessFile(formatter, inputPath, actualOutputPath);
                onFileProcessed?.Invoke(inputPath, actualOutputPath);
                return 1;
            }

            throw new FileNotFoundException($"Input path not found: {inputPath}", inputPath);
        }

        private static string EnsureTrailingSeparator(string path)
        {
            return Path.EndsInDirectorySeparator(path)
                ? path
                : path + Path.DirectorySeparatorChar;
        }
    }
}
