using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace EmberCrpg.Presentation.Ember.Audio
{
    /// <summary>
    /// Makes words out of a short piece of speech, on this computer and without a network: whisper.cpp with a small English
    /// model beside the game. The sound goes to it through a pipe and the words come back through another. Neither is ever
    /// written to a disk or a log.
    /// </summary>
    public static class SpeechRecognizer
    {
        /// <summary>Samples a second, one channel.</summary>
        public const int Rate = 16000;
        private const int LongestWait = 20000, Window = 1280; // of the 1500 steps of half a minute: a fifth faster than all of it, and as good. With 768 one sentence in thirty more was misheard
        private static readonly string[] Models = { "ggml-base.en.bin", "ggml-tiny.en.bin" }; // the better one first

        private static string _folder, _model;
        private static bool _looked;

        public static bool Available
        {
            get
            {
                if (!_looked)
                {
                    _looked = true;
                    _folder = Path.Combine(Application.streamingAssetsPath, "Models", "stt", "whisper");
                    _model = Models.Select(name => Path.Combine(_folder, name)).FirstOrDefault(File.Exists);
                }
                return _model != null && File.Exists(Path.Combine(_folder, "whisper-cli.exe"));
            }
        }

        public static string Model => Available ? Path.GetFileNameWithoutExtension(_model) : "none";

        /// <param name="hint">Words that are likely here: names of the people about, and what one can do. It never adds a word by itself.</param>
        /// <returns>What was said, or nothing where no words were in it.</returns>
        public static Task<string> Transcribe(float[] sound, string hint, CancellationToken stop)
        {
            if (!Available) throw new InvalidOperationException("no speech model");
            string folder = _folder, model = _model;
            int threads = Math.Max(2, Math.Min(6, Environment.ProcessorCount / 2)); // asked of the system, for this may run beside the game
            return Task.Run(() => Hear(folder, model, threads, sound, hint, stop), stop);
        }

        private static string Hear(string folder, string model, int threads, float[] sound, string hint, CancellationToken stop)
        {
            var info = new ProcessStartInfo
            {
                FileName = Path.Combine(folder, "whisper-cli.exe"),
                // "-of" only keeps its own output on this side of the pipe, no file is asked for.
                Arguments = $"-m \"{model}\" -f - -of words -nt -np -l en -ng -t {threads} -ac {Window}" + (string.IsNullOrWhiteSpace(hint) ? string.Empty : $" --prompt \"{Regex.Replace(hint, "[\"\\\\\r\n]", " ")}\""),
                WorkingDirectory = folder, UseShellExecute = false, CreateNoWindow = true,
                RedirectStandardInput = true, RedirectStandardOutput = true, RedirectStandardError = true, StandardOutputEncoding = Encoding.UTF8,
            };
            using var process = Process.Start(info);
            using var ends = stop.Register(() => Kill(process));
            process.ErrorDataReceived += (_, __) => { };
            process.BeginErrorReadLine();
            var words = process.StandardOutput.ReadToEndAsync();
            var wave = Wave(sound);
            process.StandardInput.BaseStream.Write(wave, 0, wave.Length);
            process.StandardInput.Close();
            Array.Clear(wave, 0, wave.Length);
            if (!process.WaitForExit(LongestWait)) Kill(process);
            stop.ThrowIfCancellationRequested();
            return Clean(words.GetAwaiter().GetResult());
        }

        private static void Kill(Process process)
        {
            try { if (!process.HasExited) process.Kill(); }
            catch (Exception e) when (e is InvalidOperationException || e is System.ComponentModel.Win32Exception) { }
        }

        // What it writes for sounds that are no words, in brackets or between stars, is not what anybody said.
        public static string Clean(string heard) => Regex.Replace(Regex.Replace(heard ?? string.Empty, @"\[[^\]]*\]|\([^)]*\)|\*[^*]*\*|♪", " "), @"\s+", " ").Trim();

        // As loud as it can be without clipping: a quiet voice is as good as a loud one.
        public static byte[] Wave(float[] sound)
        {
            float peak = 0.0001f;
            foreach (float sample in sound) peak = Mathf.Max(peak, Mathf.Abs(sample));
            float gain = Mathf.Min(12f, 0.9f / peak);
            var bytes = new byte[44 + sound.Length * 2];
            void Text(int at, string text) => Encoding.ASCII.GetBytes(text, 0, text.Length, bytes, at);
            void Number(int at, int value, int size) { for (int i = 0; i < size; i++) bytes[at + i] = (byte)(value >> 8 * i); }
            Text(0, "RIFF"); Number(4, bytes.Length - 8, 4); Text(8, "WAVEfmt "); Number(16, 16, 4); Number(20, 1, 2); Number(22, 1, 2);
            Number(24, Rate, 4); Number(28, Rate * 2, 4); Number(32, 2, 2); Number(34, 16, 2); Text(36, "data"); Number(40, sound.Length * 2, 4);
            for (int i = 0; i < sound.Length; i++) Number(44 + i * 2, (short)Mathf.Clamp(sound[i] * gain * 32767f, -32768f, 32767f), 2);
            return bytes;
        }
    }
}
