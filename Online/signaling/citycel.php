<?php
// Lets two copies of CityCelTest find each other over the internet: it passes the offer of one and the answer of the other, twice about 700 bytes of text. Never anything of a game.
// Upload this one file. It writes citycel-state.php beside itself. PHP 8.0 or later, nothing else. Online/signaling/README.md says the rest.
//
// POST a JSON object, get one: {"ok":true,...} or {"ok":false,"error":"..."}. room: SHA-256 of the host's code, 64 hex digits. net: the game's network version.
//   host   {room, net}                   -> {secret}             opens the room, or takes it over. Gone after 15 s without a poll
//   poll   {room, secret}                -> {offers:[{ticket, offer}]}   those not answered yet, again each time
//   answer {room, secret, ticket, answer}-> {}
//   leave  {room, secret}                -> {}
//   join   {room, net, offer}            -> {ticket}             offer and answer are dropped 60 s after the join
//   wait   {room, ticket}                -> {answer}             null until the host has answered
// A browser lets a page read the answers only if they name its origin: only the game's own page, PAGE, is named, and nobody's cookies or passwords are ever asked for.
// error: none (no such game, or not this secret), version, full, silent (nobody there for this ticket), slow (too many tries, wait a minute), bad (not such a request).
declare(strict_types=1);

const PROTOCOL = 1;
const PAGE = 'https://vchelaru.github.io';           // the origin of the game in a browser, without a path
const STATE = __DIR__ . '/citycel-state.php';       // Apache runs it like this file, and its first line ends it: nobody reads it over the web
const GUARD = "<?php exit; ?>\n";
const BODY = 16384;                                 // bytes of a request
const SDP = 4096;                                   // bytes of an offer or answer. Ours have 600 to 700 with three addresses, and about 80 more for each further one
const HOST_LIFE = 15.0;                             // s without a poll
const SDP_LIFE = 60.0;
const WINDOW = 60.0;                                // s that the counts below are for
const ROOMS = 100;
const WAITING = 3;                                  // joiners of one room that have no answer yet
const PER_ADDRESS = ['all' => 600, 'host' => 30, 'join' => 40, 'wrong' => 5];
const PER_ROOM = 10;                                // joins
const ADDRESSES = 5000;                             // that are counted at once

// Only php -S on a developer's computer can make the clock run faster, for Tests/signal_check.py. No request and no web server can.
$fast = PHP_SAPI === 'cli-server' ? (int)getenv('CITYCEL_SIGNAL_TEST') : 0;
define('FAST', $fast >= 2 && $fast <= 100 ? $fast : 1);

header('Cache-Control: no-store');
header('X-Content-Type-Options: nosniff');
header('Vary: Origin');
$page = ($_SERVER['HTTP_ORIGIN'] ?? '') === PAGE;
if ($page) header('Access-Control-Allow-Origin: ' . PAGE);
$method = $_SERVER['REQUEST_METHOD'] ?? '';
if ($method === 'OPTIONS') {                        // what a browser asks before the page's first POST. It touches no state and counts for no limit
    if ($page) {
        header('Access-Control-Allow-Methods: POST');
        header('Access-Control-Allow-Headers: Content-Type');
        header('Access-Control-Max-Age: 7200');
    }
    http_response_code(204);
    exit;
}
if ($method === 'GET' || $method === 'HEAD') {
    header('Content-Type: text/plain; charset=utf-8');
    echo 'citycel signaling ' . PROTOCOL . "\n";
    exit;
}
if ($method !== 'POST') {
    http_response_code(405);
    header('Allow: GET, POST, OPTIONS');
    exit;
}
header('Content-Type: application/json');

function reply(array $says): void
{
    echo json_encode(['ok' => true] + $says, JSON_UNESCAPED_SLASHES);
    exit;
}

function refuse(string $error): void
{
    echo json_encode(['ok' => false, 'error' => $error]);
    exit;
}

function hex(mixed $value, int $digits): bool
{
    return is_string($value) && strlen($value) === $digits && strspn($value, '0123456789abcdef') === $digits;
}

function sdp(mixed $value): bool
{
    return is_string($value) && strlen($value) >= 4 && strlen($value) <= SDP && str_starts_with($value, 'v=0') && preg_match('/\A[\x20-\x7E\r\n]+\z/', $value) === 1;
}

/** The request, with exactly the fields of what it asks for, each checked. */
function asked(): array
{
    if ((int)($_SERVER['CONTENT_LENGTH'] ?? 0) > BODY) refuse('bad');
    $body = file_get_contents('php://input', false, null, 0, BODY + 1);
    if (!is_string($body) || strlen($body) > BODY) refuse('bad');
    try {
        $r = json_decode($body, true, 3, JSON_THROW_ON_ERROR);
    } catch (JsonException) {
        refuse('bad');
    }
    if (!is_array($r)) refuse('bad');
    $fields = [
        'host' => ['room', 'net'], 'poll' => ['room', 'secret'], 'answer' => ['room', 'secret', 'ticket', 'answer'],
        'leave' => ['room', 'secret'], 'join' => ['room', 'net', 'offer'], 'wait' => ['room', 'ticket'],
    ];
    $do = $r['do'] ?? null;
    if (!is_string($do) || !isset($fields[$do]) || count($r) !== count($fields[$do]) + 1) refuse('bad');
    foreach ($fields[$do] as $name) {
        $value = $r[$name] ?? null;
        $fine = match ($name) {
            'room' => hex($value, 64),
            'secret', 'ticket' => hex($value, 32),
            'net' => is_int($value) && $value >= 0 && $value <= 65535,
            'offer', 'answer' => sdp($value),
        };
        if (!$fine) refuse('bad');
    }
    return $r;
}

/** One more of this kind in this minute. False: too many. $count: [since, how many], or null. */
function counted(?array &$count, float $now, int $most): bool
{
    if ($count === null || $now - $count[0] >= WINDOW / FAST) $count = [$now, 0];
    if ($count[1] >= $most) return false;
    $count[1]++;
    return true;
}

function sweep(array &$state, float $now): void
{
    foreach ($state['rooms'] as $room => $r) {
        if ($now - $r['seen'] > HOST_LIFE / FAST) {
            unset($state['rooms'][$room]);
            continue;
        }
        foreach ($r['waiting'] as $ticket => $w) {
            if ($now - $w['made'] > SDP_LIFE / FAST) unset($state['rooms'][$room]['waiting'][$ticket]);
        }
        if ($r['joins'] !== null && $now - $r['joins'][0] >= WINDOW / FAST) $state['rooms'][$room]['joins'] = null;
    }
    foreach ($state['from'] as $who => $counts) {
        foreach ($counts as $kind => $c) {
            if ($now - $c[0] >= WINDOW / FAST) unset($state['from'][$who][$kind]);
        }
        if ($state['from'][$who] === []) unset($state['from'][$who]);
    }
}

/** What the request does to the state, and the answer to it. */
function act(array $r, array &$state, float $now): array
{
    sweep($state, $now);
    // The address is only ever kept as a hash with a salt that lives in the state alone.
    $who = substr(hash('sha256', $state['salt'] . '|' . ($_SERVER['REMOTE_ADDR'] ?? '')), 0, 24);
    if (!isset($state['from'][$who]) && count($state['from']) >= ADDRESSES) return ['error' => 'slow'];
    $state['from'][$who] ??= [];
    $mine = &$state['from'][$who];
    $mine['all'] ??= null;
    if (!counted($mine['all'], $now, PER_ADDRESS['all'])) return ['error' => 'slow'];

    $name = $r['room'];
    $room = $state['rooms'][$name] ?? null;
    $hosts = $room !== null && isset($r['secret']) && hash_equals($room['secret'], hash('sha256', $r['secret']));
    switch ($r['do']) {
        case 'host':
            $mine['host'] ??= null;
            if (!counted($mine['host'], $now, PER_ADDRESS['host'])) return ['error' => 'slow'];
            if ($room === null && count($state['rooms']) >= ROOMS) return ['error' => 'slow'];
            $secret = bin2hex(random_bytes(16));
            $state['rooms'][$name] = ['net' => $r['net'], 'secret' => hash('sha256', $secret), 'seen' => $now, 'joins' => null, 'waiting' => []];
            return ['secret' => $secret];

        case 'poll':
            if (!$hosts) return ['error' => 'none'];
            $state['rooms'][$name]['seen'] = $now;
            $offers = [];
            foreach ($room['waiting'] as $w) {
                if ($w['answer'] === null) $offers[] = ['ticket' => $w['ticket'], 'offer' => $w['offer']];
            }
            return ['offers' => $offers];

        case 'answer':
            if (!$hosts) return ['error' => 'none'];
            $state['rooms'][$name]['seen'] = $now;
            $key = hash('sha256', $r['ticket']);
            if (!isset($room['waiting'][$key])) return ['error' => 'silent'];
            $state['rooms'][$name]['waiting'][$key]['answer'] = $r['answer'];
            return [];

        case 'leave':
            if (!$hosts) return ['error' => 'none'];
            unset($state['rooms'][$name]);
            return [];

        case 'join':
            if (isset($mine['wrong']) && $mine['wrong'][1] >= PER_ADDRESS['wrong']) return ['error' => 'slow'];
            $mine['join'] ??= null;
            if (!counted($mine['join'], $now, PER_ADDRESS['join'])) return ['error' => 'slow'];
            if ($room === null) {
                $mine['wrong'] ??= null;
                counted($mine['wrong'], $now, PER_ADDRESS['wrong']);
                return ['error' => 'none'];
            }
            if ($room['net'] !== $r['net']) return ['error' => 'version'];
            if (!counted($state['rooms'][$name]['joins'], $now, PER_ROOM)) return ['error' => 'slow'];
            $open = 0;
            foreach ($room['waiting'] as $w) {
                if ($w['answer'] === null) $open++;
            }
            if ($open >= WAITING || count($room['waiting']) >= WAITING * 4) return ['error' => 'full'];
            $ticket = bin2hex(random_bytes(16));
            $state['rooms'][$name]['waiting'][hash('sha256', $ticket)] = ['ticket' => $ticket, 'made' => $now, 'offer' => $r['offer'], 'answer' => null];
            return ['ticket' => $ticket];

        default:                                        // wait
            $w = $room['waiting'][hash('sha256', $r['ticket'])] ?? null;
            if ($w === null) return ['error' => 'silent'];
            return ['answer' => $w['answer']];
    }
}

$r = asked();
// One request at a time has the file, from reading it to having written it, so none loses what another changed.
$file = fopen(STATE, 'c+');
if ($file === false || !flock($file, LOCK_EX)) {
    http_response_code(500);
    refuse('bad');
}
@chmod(STATE, 0600);
$text = stream_get_contents($file);
$state = is_string($text) && str_starts_with($text, GUARD) ? json_decode(substr($text, strlen(GUARD)), true) : null;
if (!is_array($state) || !is_string($state['salt'] ?? null) || !is_array($state['rooms'] ?? null) || !is_array($state['from'] ?? null)) {
    $state = ['salt' => bin2hex(random_bytes(16)), 'rooms' => [], 'from' => []];     // new, or cut off while it was written: all hosts open their rooms again at their next poll
}
$says = act($r, $state, microtime(true));
rewind($file);
ftruncate($file, 0);
fwrite($file, GUARD . json_encode($state, JSON_UNESCAPED_SLASHES));
fflush($file);
flock($file, LOCK_UN);
fclose($file);
isset($says['error']) ? refuse($says['error']) : reply($says);
