// Host-only replay of the production finger state machine and UDP protocol.
#include <SDL.h>
#include <assert.h>
#include <stdio.h>
#include <string.h>
#include <unistd.h>

enum { PanelWidth = 1240, PanelHeight = 1080 };
#include "../presenter/touch.h"

static struct touchpad pad = { .socket = -1 };
static int listener;

static void finger(Uint32 type, int id, float x, float y) {
    SDL_Event event = {0};
    event.type = type;
    event.tfinger.touchId = 1;
    event.tfinger.fingerId = id;
    event.tfinger.x = x;
    event.tfinger.y = y;
    touch_event(&pad, &event);
}

static void expect(int kind, float dx, float dy) {
    unsigned char data[40];
    assert(recv(listener, data, sizeof data, MSG_DONTWAIT) == 36);
    for (int i = 0; i < 16; i++) assert(data[i] == i);
    int action;
    float x, y;
    memcpy(&action, data + 24, 4);
    memcpy(&x, data + 28, 4);
    memcpy(&y, data + 32, 4);
    assert(action == kind && x == dx && y == dy);
}

int main(void) {
    struct sockaddr_in addr = {.sin_family = AF_INET, .sin_addr.s_addr = htonl(INADDR_LOOPBACK)};
    socklen_t len = sizeof addr;
    listener = socket(AF_INET, SOCK_DGRAM, 0);
    assert(listener >= 0 && bind(listener, (struct sockaddr *)&addr, len) == 0);
    assert(getsockname(listener, (struct sockaddr *)&addr, &len) == 0);
    FILE *session = fopen("touch", "w");
    assert(session);
    fprintf(session, "%u 000102030405060708090A0B0C0D0E0F", ntohs(addr.sin_port));
    fclose(session);

    finger(SDL_FINGERDOWN, 5, .25f, .5f);
    finger(SDL_FINGERUP, 5, .25f, .5f);
    expect(BeginDrag, 0, 0);
    expect(EndDrag, 0, 0);
    finger(SDL_FINGERDOWN, 8, .75f, .25f);
    finger(SDL_FINGERDOWN, 9, .5f, .5f);
    finger(SDL_FINGERMOTION, 9, .25f, .5f);
    finger(SDL_FINGERMOTION, 8, .5f, .5f);
    expect(BeginDrag, 0, 0);
    expect(Drag, -310, 270);
    SDL_Event focus = {0};
    focus.window.type = SDL_WINDOWEVENT;
    focus.window.event = SDL_WINDOWEVENT_FOCUS_LOST;
    touch_event(&pad, &focus);
    expect(EndDrag, 0, 0);
    finger(SDL_FINGERMOTION, 8, .25f, .5f);
    assert(recv(listener, &focus, sizeof focus, MSG_DONTWAIT) < 0);
    close(listener);
    close(pad.socket);
}
