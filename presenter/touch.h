#pragma once
#include <arpa/inet.h>
#include <stdint.h>
#include <time.h>

// Only the secondary SDL window supplies events. Never synthesize mouse input.
struct touchpad {
    int socket;
    SDL_TouchID device;
    SDL_FingerID finger;
    float x, y;
    int active;
    uint8_t token[16];
};

static int connect_camera(struct touchpad *pad) {
    FILE *file = fopen("touch", "r");
    if (!file) return 0;
    unsigned port;
    int ok = fscanf(file, "%u", &port) == 1 && port > 0 && port <= 65535;
    for (int i = 0; ok && i < 16; i++)
        ok = fscanf(file, "%2hhx", &pad->token[i]) == 1;
    fclose(file);
    if (!ok) return 0;
    struct sockaddr_in peer = {
        .sin_family = AF_INET, .sin_port = htons(port),
        .sin_addr.s_addr = htonl(INADDR_LOOPBACK)
    };
    int fd = socket(AF_INET, SOCK_DGRAM | SOCK_CLOEXEC | SOCK_NONBLOCK, 0);
    if (fd < 0) return 0;
    if (connect(fd, (struct sockaddr *)&peer, sizeof peer)) {
        close(fd);
        return 0;
    }
    pad->socket = fd;
    return 1;
}

enum { BeginDrag, Drag, EndDrag };

static void send_motion(struct touchpad *pad, uint32_t kind, float x, float y) {
    // Little-endian ARM64 and Unity x64. Expire packets across pauses/stalls.
    struct timespec ts;
    clock_gettime(CLOCK_REALTIME, &ts);
    uint64_t ms = ts.tv_sec * 1000ULL + ts.tv_nsec / 1000000;
    uint8_t data[36];
    memcpy(data, pad->token, 16);
    memcpy(data + 16, &ms, 8);
    memcpy(data + 24, &kind, 4);
    memcpy(data + 28, &x, 4);
    memcpy(data + 32, &y, 4);
    if (send(pad->socket, data, sizeof data, 0) < 0) pad->active = 0;
}

static void touch_event(struct touchpad *pad, const SDL_Event *event) {
    const SDL_TouchFingerEvent *f = &event->tfinger;
    if (event->type == SDL_WINDOWEVENT &&
        (event->window.event == SDL_WINDOWEVENT_FOCUS_LOST ||
         event->window.event == SDL_WINDOWEVENT_HIDDEN)) {
        if (pad->active) send_motion(pad, EndDrag, 0, 0);
        pad->active = 0;
    } else if (event->type == SDL_FINGERDOWN && !pad->active) {
        if (pad->socket < 0 && !connect_camera(pad)) return;
        pad->active = 1;
        pad->device = f->touchId;
        pad->finger = f->fingerId;
        pad->x = f->x;
        pad->y = f->y;
        send_motion(pad, BeginDrag, 0, 0);
    } else if ((event->type == SDL_FINGERUP || event->type == SDL_FINGERMOTION) &&
               pad->active && f->touchId == pad->device && f->fingerId == pad->finger) {
        if (event->type == SDL_FINGERUP) {
            pad->active = 0;
            send_motion(pad, EndDrag, 0, 0);
            return;
        }
        float dx = (f->x - pad->x) * PanelWidth;
        float dy = (f->y - pad->y) * PanelHeight;
        pad->x = f->x;
        pad->y = f->y;
        if (dx || dy) send_motion(pad, Drag, dx, dy);
    }
}
