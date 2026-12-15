window.audioRecorder = {
    mediaRecorder: null,
    audioChunks: [],
    stream: null,

    start: async function () {
        try {
            this.stream = await navigator.mediaDevices.getUserMedia({
                audio: {
                    echoCancellation: true,
                    noiseSuppression: true,
                    sampleRate: 16000
                }
            });

            this.mediaRecorder = new MediaRecorder(this.stream, {
                mimeType: 'audio/webm;codecs=opus'
            });

            this.audioChunks = [];

            this.mediaRecorder.ondataavailable = (e) => {
                if (e.data.size > 0) {
                    this.audioChunks.push(e.data);
                }
            };

            // Samla data var 4:e sekund (bra balans för latency vs kvalitet)
            this.mediaRecorder.start(4000);
            return true;
        } catch (err) {
            console.error("Kunde inte starta mikrofon:", err);
            throw err;
        }
    },

    // Hämtar nuvarande chunk utan att stoppa inspelningen
    getCurrentChunk: function () {
        return new Promise((resolve) => {
            if (!this.mediaRecorder || this.mediaRecorder.state === "inactive") {
                resolve(null);
                return;
            }

            // Tvinga fram en dataavailable
            this.mediaRecorder.requestData();

            // Vänta lite så att eventet hinner komma
            setTimeout(() => {
                if (this.audioChunks.length === 0) {
                    resolve(null);
                    return;
                }

                const blob = new Blob(this.audioChunks, { type: 'audio/webm' });
                this.audioChunks = []; // rensa för nästa chunk

                const reader = new FileReader();
                reader.onloadend = () => {
                    const base64 = reader.result.split(',')[1];
                    resolve(base64);
                };
                reader.readAsDataURL(blob);
            }, 200);
        });
    },

    stop: function () {
        return new Promise((resolve) => {
            if (!this.mediaRecorder) {
                resolve(null);
                return;
            }

            this.mediaRecorder.onstop = () => {
                const blob = new Blob(this.audioChunks, { type: 'audio/webm' });
                this.audioChunks = [];

                if (this.stream) {
                    this.stream.getTracks().forEach(t => t.stop());
                }

                const reader = new FileReader();
                reader.onloadend = () => {
                    const base64 = reader.result.split(',')[1];
                    resolve(base64);
                };
                reader.readAsDataURL(blob);
            };

            this.mediaRecorder.stop();
        });
    }
};