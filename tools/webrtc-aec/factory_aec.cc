// WebRTC APM(AEC3)을 C 함수로 감싼다. Unity가 P/Invoke로 부른다.
// 모든 프레임은 10 ms 모노 float [-1, 1]이다.
// render(스피커로 나간 소리)는 오디오 스레드, capture(마이크)는 메인 스레드에서 불러도 된다(APM이 내부에서 잠근다).
#include "webrtc/api/audio/audio_processing.h"
#include "webrtc/api/scoped_refptr.h"

#define EXPORT extern "C" __declspec(dllexport)

namespace {
struct Aec {
  rtc::scoped_refptr<webrtc::AudioProcessing> apm;
  webrtc::StreamConfig render;
  webrtc::StreamConfig capture;
};
}  // namespace

EXPORT void* factory_aec_create(int render_rate, int capture_rate) {
  webrtc::AudioProcessing::Config config;
  config.echo_canceller.enabled = true;
  config.echo_canceller.mobile_mode = false;
  config.high_pass_filter.enabled = true;
  auto* aec = new Aec{webrtc::AudioProcessingBuilder().SetConfig(config).Create(),
                      webrtc::StreamConfig(render_rate, 1),
                      webrtc::StreamConfig(capture_rate, 1)};
  if (!aec->apm) {
    delete aec;
    return nullptr;
  }
  return aec;
}

EXPORT void factory_aec_destroy(void* handle) { delete static_cast<Aec*>(handle); }

EXPORT int factory_aec_process_render(void* handle, float* frame) {
  auto* aec = static_cast<Aec*>(handle);
  float* channels[1] = {frame};
  return aec->apm->ProcessReverseStream(channels, aec->render, aec->render, channels);
}

EXPORT int factory_aec_process_capture(void* handle, float* frame, int delay_ms) {
  auto* aec = static_cast<Aec*>(handle);
  aec->apm->set_stream_delay_ms(delay_ms);
  float* channels[1] = {frame};
  return aec->apm->ProcessStream(channels, aec->capture, aec->capture, channels);
}
