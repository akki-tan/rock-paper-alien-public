"""
realtime_inference_gesture_v5.py

Inferensi real-time: deteksi tangan -> normalisasi landmark -> render
skeleton -> klasifikasi CNN (rock/paper/peace/metal/none) -> kirim ke Unity via UDP.

Normalisasi & render skeleton HARUS memakai landmark_utils.py yang sama
dengan saat merekam dataset, supaya data saat inferensi = data saat training.

File yang dibutuhkan di folder yang sama:
    hand_sign_model.tflite, class_names.txt, hand_landmarker.task, landmark_utils.py
"""

import os
import sys
import ctypes
import cv2
import csv
import numpy as np
import socket
import time
from collections import deque, Counter
from ai_edge_litert.interpreter import Interpreter

import mediapipe as mp
from mediapipe.tasks import python as mp_python
from mediapipe.tasks.python import vision as mp_vision

from landmark_utils import normalize_landmarks, draw_skeleton, koreksi_handedness, samakan_orientasi, HAND_CONNECTIONS

# KONFIGURASI 

# Jendela debug tampil kecuali dijalankan dengan --no-debug (dikirim Unity saat build final).
TAMPILKAN_DEBUG = "--no-debug" not in sys.argv
# PID Unity dari --parent-pid. Kalau Unity sudah tidak berjalan, program berhenti sendiri.
PID_INDUK = None
if "--parent-pid" in sys.argv:
    try:
        PID_INDUK = int(sys.argv[sys.argv.index("--parent-pid") + 1])
    except (ValueError, IndexError):
        PID_INDUK = None
JEDA_CEK_INDUK = 2.0  # detik
# File dibaca relatif ke lokasi script/exe, bukan ke folder tempat perintah dijalankan.
FOLDER_UTAMA = (os.path.dirname(sys.executable) if getattr(sys, "frozen", False)
                else os.path.dirname(os.path.abspath(__file__)))

PATH_MODEL = os.path.join(FOLDER_UTAMA, "hand_sign_model.tflite")
PATH_NAMA_KELAS = os.path.join(FOLDER_UTAMA, "class_names.txt")
PATH_HAND_LANDMARKER = os.path.join(FOLDER_UTAMA, "hand_landmarker.task")

UKURAN_GAMBAR = 128  

INDEKS_KAMERA = 0

IP_UNITY = "127.0.0.1"
PORT_UNITY = 5555

CONFIDENCE_THRESHOLD = 0.65
SMOOTHING_WINDOW = 5    # jumlah prediksi terakhir yang di-majority-vote
JEDA_KIRIM = 0.15       # detik, jeda minimal antar kirim UDP (kalau label sama)

JUMLAH_TANGAN = 2
BATAS_FRAME_HILANG = 5  # frame berturut-turut hilang sebelum dianggap "none"

# Nama file pakai timestamp, biar tiap run tidak menimpa file sebelumnya.
PATH_LOG_FPS = f"fps_log_{time.strftime('%Y%m%d_%H%M%S')}.csv"
INTERVAL_LOG_FPS = 1.0  # detik, seberapa sering baris FPS ditulis ke CSV

# Tangan harus kedeteksi N frame berturut-turut sebelum diklasifikasi (saring phantom detection).
MIN_FRAME_BERURUTAN = 3

WARNA_KANAN = (0, 255, 0)
WARNA_KIRI = (0, 140, 255)

def induk_masih_hidup(pid):
    """Cek proses Unity masih berjalan (khusus Windows, tanpa psutil)."""
    if pid is None or sys.platform != "win32":
        return True
    SYNCHRONIZE = 0x00100000
    WAIT_TIMEOUT = 0x102
    handle = ctypes.windll.kernel32.OpenProcess(SYNCHRONIZE, False, pid)
    if not handle:
        return False
    hasil = ctypes.windll.kernel32.WaitForSingleObject(handle, 0)
    ctypes.windll.kernel32.CloseHandle(handle)
    return hasil == WAIT_TIMEOUT

def kirim_gesture_gabungan(soket, label_sekarang, confidence_sekarang, label_terakhir_terkirim,
                           status_kirim, waktu_ambil_frame, tangan_ada):
    """Kirim 1 paket UDP gabungan (Right+Left) kalau label berubah, status
    tangan berubah, atau jeda sudah lewat. Digabung supaya Unity menerima
    kedua sisi dari frame yang sama.

    Format pesan:
    "RightLabel|RightConf|LeftLabel|LeftConf|SendUnixTime|CaptureUnixTime|RightPresent|LeftPresent"
    - SendUnixTime - CaptureUnixTime = waktu proses MediaPipe+CNN+smoothing.
    - Present = 1 kalau tangan benar-benar terlihat, 0 kalau hilang.
    """
    sekarang = time.time()
    berubah = (label_sekarang["Right"] != label_terakhir_terkirim["Right"] or
               label_sekarang["Left"] != label_terakhir_terkirim["Left"] or
               tangan_ada != status_kirim["tangan_ada_terakhir"])
    jeda_lewat = sekarang - status_kirim["waktu_kirim_terakhir"] > JEDA_KIRIM

    if berubah or jeda_lewat:
        pesan = (f"{label_sekarang['Right']}|{confidence_sekarang['Right']:.2f}|"
                 f"{label_sekarang['Left']}|{confidence_sekarang['Left']:.2f}|"
                 f"{sekarang:.6f}|{waktu_ambil_frame:.6f}|"
                 f"{int(tangan_ada['Right'])}|{int(tangan_ada['Left'])}")
        soket.sendto(pesan.encode("utf-8"), (IP_UNITY, PORT_UNITY))
        label_terakhir_terkirim["Right"] = label_sekarang["Right"]
        label_terakhir_terkirim["Left"] = label_sekarang["Left"]
        status_kirim["tangan_ada_terakhir"] = dict(tangan_ada)
        status_kirim["waktu_kirim_terakhir"] = sekarang


# SETUP MODEL KLASIFIKASI (TFLite)
with open(PATH_NAMA_KELAS) as file_kelas:
    nama_kelas = [baris.strip() for baris in file_kelas if baris.strip()]

print("Memuat model klasifikasi TFLite...")
model_klasifikasi = Interpreter(model_path=PATH_MODEL)
model_klasifikasi.allocate_tensors()
detail_input = model_klasifikasi.get_input_details()
detail_output = model_klasifikasi.get_output_details()
print("Kelas (urutan harus sama dengan class_names.txt hasil training):", nama_kelas)

# SETUP HAND LANDMARKER (MediaPipe Tasks API)
print("Memuat model deteksi tangan...")
opsi_dasar = mp_python.BaseOptions(model_asset_path=PATH_HAND_LANDMARKER)
opsi_pendeteksi = mp_vision.HandLandmarkerOptions(
    base_options=opsi_dasar,
    num_hands=JUMLAH_TANGAN,
    min_hand_detection_confidence=0.7,
    min_tracking_confidence=0.6,
    running_mode=mp_vision.RunningMode.VIDEO,
)
pendeteksi_tangan = mp_vision.HandLandmarker.create_from_options(opsi_pendeteksi)

soket = socket.socket(socket.AF_INET, socket.SOCK_DGRAM)
kamera = cv2.VideoCapture(INDEKS_KAMERA)

# Buffer 1 frame supaya read() selalu ambil frame terbaru (efek tergantung driver kamera).
kamera.set(cv2.CAP_PROP_BUFFERSIZE, 1)

prediksi_terakhir = {
    "Right": deque(maxlen=SMOOTHING_WINDOW),
    "Left": deque(maxlen=SMOOTHING_WINDOW),
}

# Snapshot terkini tiap sisi, dikirim gabungan di akhir tiap iterasi.
label_sekarang = {"Right": "none", "Left": "none"}
confidence_sekarang = {"Right": 0.0, "Left": 0.0}

# Snapshot yang sudah benar-benar terkirim, untuk deteksi perubahan.
label_terakhir_terkirim = {"Right": "none", "Left": "none"}
status_kirim = {
    "waktu_kirim_terakhir": 0.0,
    "tangan_ada_terakhir": {"Right": False, "Left": False},
}

# Awalnya dianggap hilang (belum ada tangan sama sekali).
jumlah_frame_hilang = {"Right": BATAS_FRAME_HILANG, "Left": BATAS_FRAME_HILANG}
urutan_terdeteksi = {"Right": 0, "Left": 0}

print("Menjalankan inferensi + deteksi tangan. Tekan 'q' untuk keluar.")

# SETUP FPS LOGGING
file_log_fps = open(PATH_LOG_FPS, "w", newline="")
penulis_log_fps = csv.writer(file_log_fps)
penulis_log_fps.writerow(["elapsed_sec", "instant_fps", "avg_fps_window", "frame_count_window"])

waktu_frame_sebelumnya = time.time()
waktu_mulai = time.time()
waktu_mulai_jendela = time.time()
jumlah_frame_jendela = 0
fps_sesaat = 0.0
waktu_cek_induk_terakhir = time.time()

while True:
    if PID_INDUK is not None and time.time() - waktu_cek_induk_terakhir > JEDA_CEK_INDUK:
        waktu_cek_induk_terakhir = time.time()
        if not induk_masih_hidup(PID_INDUK):
            print("Unity sudah tidak berjalan, program berhenti.")
            break
    berhasil, frame = kamera.read()
    if not berhasil:
        break

    # Titik awal pengukuran delay total (sedekat mungkin ke momen capture).
    waktu_ambil_frame = time.time()

    frame = cv2.flip(frame, 1)
    tinggi, lebar, _ = frame.shape
    tampilan = frame.copy()

    # HITUNG FPS
    waktu_sekarang = time.time()
    selisih_waktu = waktu_sekarang - waktu_frame_sebelumnya
    fps_sesaat = 1.0 / selisih_waktu if selisih_waktu > 0 else 0.0
    waktu_frame_sebelumnya = waktu_sekarang
    jumlah_frame_jendela += 1

    frame_rgb = cv2.cvtColor(frame, cv2.COLOR_BGR2RGB)
    gambar_mp = mp.Image(image_format=mp.ImageFormat.SRGB, data=frame_rgb)

    timestamp_ms_frame = int(time.time() * 1000)
    hasil_deteksi = pendeteksi_tangan.detect_for_video(gambar_mp, timestamp_ms_frame)

    terdeteksi_frame_ini = set()

    if hasil_deteksi.hand_landmarks:
        for indeks_tangan, landmark_tangan in enumerate(hasil_deteksi.hand_landmarks):

            handedness_mentah = hasil_deteksi.handedness[indeks_tangan][0].category_name
            skor_handedness = hasil_deteksi.handedness[indeks_tangan][0].score
            sisi_tangan = koreksi_handedness(handedness_mentah)

            if sisi_tangan not in ("Right", "Left"):
                continue

            terdeteksi_frame_ini.add(sisi_tangan)
            jumlah_frame_hilang[sisi_tangan] = 0
            urutan_terdeteksi[sisi_tangan] += 1

            warna = WARNA_KANAN if sisi_tangan == "Right" else WARNA_KIRI
            teks_sisi = "KANAN" if sisi_tangan == "Right" else "KIRI"

            # Koordinat piksel mentah, dipakai untuk overlay & normalisasi
            titik_piksel = np.array([(lm.x * lebar, lm.y * tinggi) for lm in landmark_tangan])
            titik_int = titik_piksel.astype(int)

            for titik_a, titik_b in HAND_CONNECTIONS:
                cv2.line(tampilan, tuple(titik_int[titik_a]), tuple(titik_int[titik_b]), warna, 2)
            for titik in titik_int:
                cv2.circle(tampilan, tuple(titik), 4, warna, -1)

            x_min, y_min = titik_int[:, 0].min(), titik_int[:, 1].min()
            x_max, y_max = titik_int[:, 0].max(), titik_int[:, 1].max()
            cv2.rectangle(tampilan, (x_min, y_min), (x_max, y_max), warna, 2)
            cv2.putText(
                tampilan, f"{teks_sisi} ({skor_handedness:.2f})",
                (x_min, max(0, y_min - 10)),
                cv2.FONT_HERSHEY_SIMPLEX, 0.7, warna, 2
            )

            # Belum cukup konsisten kedeteksi -> skip klasifikasi, overlay tetap digambar
            if urutan_terdeteksi[sisi_tangan] < MIN_FRAME_BERURUTAN:
                cv2.putText(
                    tampilan, "menunggu konfirmasi...", (x_min, y_max + 20),
                    cv2.FONT_HERSHEY_SIMPLEX, 0.6, warna, 2
                )
                continue

            # Normalisasi + render skeleton, identik dengan record_dataset.py
            ternormalisasi = normalize_landmarks(titik_piksel, sisi_tangan)
            ternormalisasi = samakan_orientasi(ternormalisasi)
            kanvas_skeleton = draw_skeleton(ternormalisasi, canvas_size=UKURAN_GAMBAR)

            if TAMPILKAN_DEBUG:
                tampilan_debug = cv2.resize(kanvas_skeleton, (280, 280), interpolation=cv2.INTER_NEAREST)
                cv2.imshow(f"CNN INPUT (skeleton) - {sisi_tangan}", tampilan_debug)

            array_gambar = kanvas_skeleton.astype('float32')
            # Tidak dibagi /255.0: Rescaling(1./255) sudah ada di dalam model (input 0-255 mentah).
            array_gambar = array_gambar.reshape(1, UKURAN_GAMBAR, UKURAN_GAMBAR, 1)

            model_klasifikasi.set_tensor(detail_input[0]['index'], array_gambar)
            model_klasifikasi.invoke()
            hasil_prediksi = model_klasifikasi.get_tensor(detail_output[0]['index'])[0]

            indeks_kelas = int(np.argmax(hasil_prediksi))
            confidence = float(hasil_prediksi[indeks_kelas])
            label = nama_kelas[indeks_kelas] if confidence >= CONFIDENCE_THRESHOLD else "none"

            prediksi_terakhir[sisi_tangan].append(label)
            label_halus = Counter(prediksi_terakhir[sisi_tangan]).most_common(1)[0][0]

            # Update snapshot saja; UDP dikirim sekali di akhir loop.
            label_sekarang[sisi_tangan] = label_halus
            confidence_sekarang[sisi_tangan] = confidence

            teks_gesture = f"{label_halus} ({confidence:.2f})"
            cv2.putText(
                tampilan, teks_gesture, (x_min, y_max + 20),
                cv2.FONT_HERSHEY_SIMPLEX, 0.7, warna, 2
            )

    for sisi in ("Right", "Left"):
        if sisi not in terdeteksi_frame_ini:
            jumlah_frame_hilang[sisi] += 1
            urutan_terdeteksi[sisi] = 0
            if jumlah_frame_hilang[sisi] >= BATAS_FRAME_HILANG:
                prediksi_terakhir[sisi].clear()
                label_sekarang[sisi] = "none"
                confidence_sekarang[sisi] = 0.0

    tangan_ada = {sisi: jumlah_frame_hilang[sisi] < BATAS_FRAME_HILANG
                  for sisi in ("Right", "Left")}

    # Kirim sekali per frame, setelah kedua sisi selesai diproses.
    kirim_gesture_gabungan(soket, label_sekarang, confidence_sekarang,
                           label_terakhir_terkirim, status_kirim,
                           waktu_ambil_frame, tangan_ada)

    cv2.putText(
        tampilan, f"FPS: {fps_sesaat:.1f}", (lebar - 150, 30),
        cv2.FONT_HERSHEY_SIMPLEX, 0.7, (0, 255, 255), 2
    )

    # Rata-rata FPS ditulis tiap INTERVAL_LOG_FPS detik, bukan tiap frame.
    if waktu_sekarang - waktu_mulai_jendela >= INTERVAL_LOG_FPS:
        detik_berlalu = waktu_sekarang - waktu_mulai
        fps_rata_jendela = jumlah_frame_jendela / (waktu_sekarang - waktu_mulai_jendela)
        penulis_log_fps.writerow([f"{detik_berlalu:.2f}", f"{fps_sesaat:.2f}",
                                  f"{fps_rata_jendela:.2f}", jumlah_frame_jendela])
        file_log_fps.flush()
        waktu_mulai_jendela = waktu_sekarang
        jumlah_frame_jendela = 0

    if TAMPILKAN_DEBUG:
        cv2.imshow("Hand Sign Inference (skeleton, Kanan/Kiri)", tampilan)
        if cv2.waitKey(1) & 0xFF == ord('q'):
            break

kamera.release()
cv2.destroyAllWindows()
soket.close()
file_log_fps.close()
print(f"Log FPS tersimpan di: {PATH_LOG_FPS}")
