
window.audioRecorder = {
    audioContext: null,
    mediaStream: null,
    processor: null,
    source: null,
    silentGain: null,

    targetSampleRate: 16000,
    sampleRate: 16000,
    isRecording: false,

    // Taligenkänning
    noiseLevel: 0.003,
    silenceDuration: 900,
    maxUtteranceDuration: 15000,
    minUtteranceDuration: 450,
    preRollDuration: 500,

    preRoll: [],
    currentUtterance: [],
    completedUtterances: [],

    isSpeaking: false,
    silenceSamples: 0,
    utteranceSamples: 0,
    droppedUtterances: 0,

    start: async function () {
        console.log("AudioRecorder: start");

        await this.stop();

        this.mediaStream = await navigator.mediaDevices.getUserMedia({
            audio: {
                channelCount: 1,
                echoCancellation: true,
                noiseSuppression: true,
                autoGainControl: true
            }
        });

        this.audioContext = new (
            window.AudioContext || window.webkitAudioContext
        )({ sampleRate: this.targetSampleRate });

        if (this.audioContext.state === "suspended") {
            await this.audioContext.resume();
        }

        this.sampleRate = this.audioContext.sampleRate;

        this.source = this.audioContext.createMediaStreamSource(
            this.mediaStream
        );

        this.processor = this.audioContext.createScriptProcessor(
            4096, 1, 1
        );

        // Förhindra att mikrofonljudet spelas upp.
        this.silentGain = this.audioContext.createGain();
        this.silentGain.gain.value = 0;

        this.preRoll = [];
        this.currentUtterance = [];
        this.completedUtterances = [];

        this.isSpeaking = false;
        this.silenceSamples = 0;
        this.utteranceSamples = 0;
        this.noiseLevel = 0.003;
        this.droppedUtterances = 0;

        this.isRecording = true;

        this.processor.onaudioprocess = (e) => {
            if (!this.isRecording) return;

            const input = e.inputBuffer.getChannelData(0);
            const frame = new Float32Array(input);

            let sum = 0;

            for (let i = 0; i < frame.length; i++) {
                sum += frame[i] * frame[i];
            }

            const rms = Math.sqrt(sum / frame.length);

            const startThreshold = Math.max(
                0.008,
                this.noiseLevel * 2.5
            );

            const continueThreshold = Math.max(
                0.006,
                this.noiseLevel * 1.8
            );

            const isSpeech = this.isSpeaking
                ? rms > continueThreshold
                : rms > startThreshold;

            if (!this.isSpeaking) {
                if (!isSpeech) {
                    // Anpassa bakgrundsnivån.
                    this.noiseLevel =
                        this.noiseLevel * 0.95 + rms * 0.05;

                    this.preRoll.push(frame);

                    const maxFrames = Math.ceil(
                        this.sampleRate *
                        this.preRollDuration / 1000 /
                        frame.length
                    );

                    while (this.preRoll.length > maxFrames) {
                        this.preRoll.shift();
                    }

                    return;
                }

                // Tal börjar.
                this.isSpeaking = true;

                this.currentUtterance = [...this.preRoll];
                this.preRoll = [];

                this.silenceSamples = 0;
                this.utteranceSamples = 0;

                console.log("AudioRecorder: Tal upptäckt");
            }

            this.currentUtterance.push(frame);
            this.utteranceSamples += frame.length;

            if (isSpeech) {
                this.silenceSamples = 0;
            } else {
                this.silenceSamples += frame.length;
            }

            const silenceMs =
                this.silenceSamples / this.sampleRate * 1000;

            const utteranceMs =
                this.utteranceSamples / this.sampleRate * 1000;

            if (
                silenceMs >= this.silenceDuration ||
                utteranceMs >= this.maxUtteranceDuration
            ) {
                this.finishUtterance();
            }
        };

        this.source.connect(this.processor);
        this.processor.connect(this.silentGain);
        this.silentGain.connect(this.audioContext.destination);

        console.log(
            "AudioRecorder ready. Actual sample rate:",
            this.sampleRate
        );

        return true;
    },

    finishUtterance: function () {
        if (!this.currentUtterance.length) return;

        const duration =
            this.utteranceSamples / this.sampleRate * 1000;

        if (duration >= this.minUtteranceDuration) {
            const totalLength = this.currentUtterance.reduce(
                (sum, frame) => sum + frame.length, 0
            );

            const merged = new Float32Array(totalLength);

            let offset = 0;

            for (const frame of this.currentUtterance) {
                merged.set(frame, offset);
                offset += frame.length;
            }

            // Konvertera alltid till 16 kHz.
            const resampled = this.resample(
                merged,
                this.sampleRate,
                this.targetSampleRate
            );

            const wav = this.floatTo16BitWAV(
                resampled,
                this.targetSampleRate
            );

            const base64 = this.arrayBufferToBase64(wav);

            // Begränsa kön utan att växa obegränsat.
            if (this.completedUtterances.length >= 8) {
                this.completedUtterances.shift();
                this.droppedUtterances++;
            }

            this.completedUtterances.push(base64);

            console.log(
                "AudioRecorder: Yttrande färdigt:",
                Math.round(duration),
                "ms"
            );
        }

        this.currentUtterance = [];
        this.isSpeaking = false;
        this.silenceSamples = 0;
        this.utteranceSamples = 0;
        this.preRoll = [];
    },

    // Linjär omsampling till 16 kHz.
    resample: function (samples, sourceRate, targetRate) {
        if (sourceRate === targetRate) {
            return samples;
        }

        const outputLength = Math.round(
            samples.length * targetRate / sourceRate
        );

        const output = new Float32Array(outputLength);

        const ratio = sourceRate / targetRate;

        for (let i = 0; i < outputLength; i++) {
            const position = i * ratio;

            const index = Math.floor(position);
            const fraction = position - index;

            const first = samples[index] || 0;
            const second = samples[index + 1] || 0;

            output[i] = first + (second - first) * fraction;
        }

        return output;
    },

    // Hämtar ett färdigt yttrande.
    // Fungerar även efter stop() så att kön kan tömmas.
    getCurrentChunk: function () {
        if (this.completedUtterances.length === 0) {
            return null;
        }

        return this.completedUtterances.shift();
    },

    stop: async function () {
        console.log("AudioRecorder: stop");

        // Spara eventuellt pågående yttrande innan stopp.
        if (this.isRecording && this.isSpeaking) {
            this.finishUtterance();
        }

        this.isRecording = false;

        if (this.processor) {
            this.processor.disconnect();
            this.processor.onaudioprocess = null;
            this.processor = null;
        }

        if (this.source) {
            this.source.disconnect();
            this.source = null;
        }

        if (this.silentGain) {
            this.silentGain.disconnect();
            this.silentGain = null;
        }

        if (this.mediaStream) {
            this.mediaStream.getTracks().forEach(t => t.stop());
            this.mediaStream = null;
        }

        if (this.audioContext) {
            await this.audioContext.close();
            this.audioContext = null;
        }

        this.preRoll = [];
        this.currentUtterance = [];
        this.isSpeaking = false;

        // completedUtterances behålls så att Live.razor
        // kan hämta de sista inspelade yttrandena.

        return true;
    },

    floatTo16BitWAV: function (samples, sampleRate) {
        const buffer = new ArrayBuffer(44 + samples.length * 2);
        const view = new DataView(buffer);

        this.writeString(view, 0, "RIFF");
        view.setUint32(4, 36 + samples.length * 2, true);
        this.writeString(view, 8, "WAVE");
        this.writeString(view, 12, "fmt ");

        view.setUint32(16, 16, true);
        view.setUint16(20, 1, true);
        view.setUint16(22, 1, true);
        view.setUint32(24, sampleRate, true);
        view.setUint32(28, sampleRate * 2, true);
        view.setUint16(32, 2, true);
        view.setUint16(34, 16, true);

        this.writeString(view, 36, "data");
        view.setUint32(40, samples.length * 2, true);

        let offset = 44;

        for (let i = 0; i < samples.length; i++, offset += 2) {
            const s = Math.max(-1, Math.min(1, samples[i]));

            view.setInt16(
                offset,
                s < 0 ? s * 0x8000 : s * 0x7FFF,
                true
            );
        }

        return buffer;
    },

    writeString: function (view, offset, string) {
        for (let i = 0; i < string.length; i++) {
            view.setUint8(offset + i, string.charCodeAt(i));
        }
    },

    arrayBufferToBase64: function (buffer) {
        const bytes = new Uint8Array(buffer);
        let binary = "";

        for (let i = 0; i < bytes.length; i++) {
            binary += String.fromCharCode(bytes[i]);
        }

        return btoa(binary);
    }
};
