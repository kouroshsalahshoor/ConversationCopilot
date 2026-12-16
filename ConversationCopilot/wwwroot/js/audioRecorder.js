window.audioRecorder = {
    audioContext: null,
    mediaStream: null,
    processor: null,
    source: null,
    audioChunks: [],
    isRecording: false,
    sampleRate: 16000,

    start: async function () {
        console.log("JS: start() anropad");

        try {
            console.log("JS: Begär mikrofon...");
            this.mediaStream = await navigator.mediaDevices.getUserMedia({
                audio: {
                    channelCount: 1,
                    echoCancellation: true,
                    noiseSuppression: true
                }
            });
            console.log("JS: Fick mediaStream");

            this.audioContext = new (window.AudioContext || window.webkitAudioContext)({
                sampleRate: 16000
            });
            console.log("JS: AudioContext skapad, sampleRate =", this.audioContext.sampleRate);

            this.source = this.audioContext.createMediaStreamSource(this.mediaStream);
            this.processor = this.audioContext.createScriptProcessor(4096, 1, 1);

            this.audioChunks = [];
            this.isRecording = true;

            this.processor.onaudioprocess = (e) => {
                if (!this.isRecording) return;
                const input = e.inputBuffer.getChannelData(0);
                this.audioChunks.push(new Float32Array(input));
            };

            this.source.connect(this.processor);
            this.processor.connect(this.audioContext.destination);

            console.log("JS: start() klar");
            return true;
        } catch (err) {
            console.error("JS: Fel i start():", err);
            throw err;
        }
    },

    // Hämtar nuvarande ljud som base64 WAV
    getCurrentChunk: function () {
        return new Promise((resolve, reject) => {
            try {
                console.log("JS: getCurrentChunk anropad");
                console.log("JS: isRecording =", this.isRecording);
                console.log("JS: antal chunks =", this.audioChunks.length);

                if (!this.isRecording || this.audioChunks.length === 0) {
                    console.log("JS: Ingen data att hämta");
                    resolve(null);
                    return;
                }

                // Samla ihop
                const chunks = this.audioChunks;
                this.audioChunks = []; // rensa

                const totalLength = chunks.reduce((sum, c) => sum + c.length, 0);
                console.log("JS: totalLength samples =", totalLength);

                const merged = new Float32Array(totalLength);
                let offset = 0;
                for (const chunk of chunks) {
                    merged.set(chunk, offset);
                    offset += chunk.length;
                }

                console.log("JS: Skapar WAV...");
                const wavBuffer = this.floatTo16BitWAV(merged, this.sampleRate || 16000);
                console.log("JS: WAV-storlek =", wavBuffer.byteLength, "bytes");

                const base64 = this.arrayBufferToBase64(wavBuffer);
                console.log("JS: base64-längd =", base64.length);

                resolve(base64);
            } catch (err) {
                console.error("JS: Fel i getCurrentChunk:", err);
                reject(err);
            }
        });
    },

    stop: function () {
        this.isRecording = false;

        if (this.processor) {
            this.processor.disconnect();
            this.processor = null;
        }
        if (this.source) {
            this.source.disconnect();
            this.source = null;
        }
        if (this.mediaStream) {
            this.mediaStream.getTracks().forEach(t => t.stop());
            this.mediaStream = null;
        }
        if (this.audioContext) {
            this.audioContext.close();
            this.audioContext = null;
        }

        return Promise.resolve(null);
    },

    // --- Hjälpfunktioner ---

    floatTo16BitWAV: function (float32Array, sampleRate) {
        const buffer = new ArrayBuffer(44 + float32Array.length * 2);
        const view = new DataView(buffer);

        // RIFF header
        this.writeString(view, 0, 'RIFF');
        view.setUint32(4, 36 + float32Array.length * 2, true);
        this.writeString(view, 8, 'WAVE');
        this.writeString(view, 12, 'fmt ');
        view.setUint32(16, 16, true);           // chunk size
        view.setUint16(20, 1, true);            // PCM
        view.setUint16(22, 1, true);            // mono
        view.setUint32(24, sampleRate, true);
        view.setUint32(28, sampleRate * 2, true);
        view.setUint16(32, 2, true);
        view.setUint16(34, 16, true);
        this.writeString(view, 36, 'data');
        view.setUint32(40, float32Array.length * 2, true);

        // PCM data
        let offset = 44;
        for (let i = 0; i < float32Array.length; i++, offset += 2) {
            let s = Math.max(-1, Math.min(1, float32Array[i]));
            view.setInt16(offset, s < 0 ? s * 0x8000 : s * 0x7FFF, true);
        }

        return buffer;
    },

    writeString: function (view, offset, string) {
        for (let i = 0; i < string.length; i++) {
            view.setUint8(offset + i, string.charCodeAt(i));
        }
    },

    arrayBufferToBase64: function (buffer) {
        let binary = '';
        const bytes = new Uint8Array(buffer);
        for (let i = 0; i < bytes.byteLength; i++) {
            binary += String.fromCharCode(bytes[i]);
        }
        return btoa(binary);
    }
};