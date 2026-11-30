using UnityEngine;
using UnityEngine.InputSystem;

// Gắn script này vào 1 GameObject rỗng trong scene. Không cần sprite/prefab nào khác.
public class TetrisGame : MonoBehaviour
{
    const int W = 10, H = 20;

    int[,] grid = new int[W, H];              // 0 = trống, 1..7 = màu khối đã đặt
    SpriteRenderer[,] cells = new SpriteRenderer[W, H];

    // 7 loại khối (tọa độ tương đối quanh tâm xoay)
    static readonly Vector2Int[][] Shapes =
    {
        new[]{ V(-1,0), V(0,0), V(1,0), V(2,0) },   // I
        new[]{ V(0,0),  V(1,0), V(0,1), V(1,1) },   // O
        new[]{ V(-1,0), V(0,0), V(1,0), V(0,1) },   // T
        new[]{ V(-1,0), V(0,0), V(0,1), V(1,1) },   // S
        new[]{ V(-1,1), V(0,1), V(0,0), V(1,0) },   // Z
        new[]{ V(-1,1), V(-1,0),V(0,0), V(1,0) },   // J
        new[]{ V(1,1),  V(-1,0),V(0,0), V(1,0) },   // L
    };
    static readonly string[] Names = { "I", "O", "T", "S", "Z", "J", "L" };
    static readonly Color[] Colors =
    {
        Color.clear,
        new Color(0.0f,0.9f,0.9f), new Color(0.95f,0.9f,0.1f), new Color(0.7f,0.3f,0.9f),
        new Color(0.3f,0.85f,0.3f), new Color(0.95f,0.25f,0.25f), new Color(0.25f,0.4f,0.95f),
        new Color(0.98f,0.6f,0.1f)
    };
    static Vector2Int V(int x, int y) { return new Vector2Int(x, y); }

    Vector2Int[] cur = new Vector2Int[4];
    Vector2Int pos;
    int curType, nextType;
    int score, lines, level = 1;
    float fallTimer, fallDelay = 0.8f, moveTimer;
    bool gameOver;

    static bool Down(Key k) { return Keyboard.current != null && Keyboard.current[k].wasPressedThisFrame; }
    static bool Held(Key k) { return Keyboard.current != null && Keyboard.current[k].isPressed; }

    void Start()
    {
        // Camera
        var cam = Camera.main;
        cam.orthographic = true;
        cam.orthographicSize = 11.5f;
        cam.transform.position = new Vector3(W / 2f - 0.5f, H / 2f - 0.5f, -10);
        cam.backgroundColor = Color.black;
        cam.clearFlags = CameraClearFlags.SolidColor;

        // Sprite trắng 1x1 tạo bằng code
        var tex = new Texture2D(1, 1);
        tex.SetPixel(0, 0, Color.white);
        tex.Apply();
        var sprite = Sprite.Create(tex, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 1);

        for (int x = 0; x < W; x++)
            for (int y = 0; y < H; y++)
            {
                var go = new GameObject("cell_" + x + "_" + y);
                go.transform.SetParent(transform);
                go.transform.position = new Vector3(x, y, 0);
                go.transform.localScale = new Vector3(0.94f, 0.94f, 1);
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = sprite;
                cells[x, y] = sr;
            }

        nextType = Random.Range(0, 7);
        Spawn();
    }

    void Spawn()
    {
        curType = nextType;
        nextType = Random.Range(0, 7);
        cur = (Vector2Int[])Shapes[curType].Clone();
        pos = new Vector2Int(4, H - 2);
        if (!Fits(cur, pos)) gameOver = true;
        Render();
    }

    bool Fits(Vector2Int[] shape, Vector2Int p)
    {
        foreach (var c in shape)
        {
            int x = p.x + c.x, y = p.y + c.y;
            if (x < 0 || x >= W || y < 0) return false;
            if (y < H && grid[x, y] != 0) return false;
        }
        return true;
    }

    void Update()
    {
        if (Down(Key.R)) Restart();
        if (gameOver) return;

        // Di chuyển trái/phải (giữ phím sẽ lặp lại)
        int dir = 0;
        if (Held(Key.LeftArrow) || Held(Key.A)) dir = -1;
        if (Held(Key.RightArrow) || Held(Key.D)) dir = 1;
        bool pressed = Down(Key.LeftArrow) || Down(Key.A)
                    || Down(Key.RightArrow) || Down(Key.D);
        moveTimer -= Time.deltaTime;
        if (dir != 0 && (pressed || moveTimer <= 0))
        {
            TryMove(dir, 0);
            moveTimer = pressed ? 0.18f : 0.05f;
        }

        // Xoay
        if (Down(Key.UpArrow) || Down(Key.W)) Rotate();

        // Thả nhanh / thả thẳng
        if (Down(Key.Space)) { HardDrop(); return; }
        float delay = (Held(Key.DownArrow) || Held(Key.S)) ? 0.04f : fallDelay;

        fallTimer += Time.deltaTime;
        if (fallTimer >= delay)
        {
            fallTimer = 0;
            if (!TryMove(0, -1)) LockPiece();
        }
    }

    bool TryMove(int dx, int dy)
    {
        var np = pos + new Vector2Int(dx, dy);
        if (!Fits(cur, np)) return false;
        pos = np;
        Render();
        return true;
    }

    void Rotate()
    {
        if (curType == 1) return; // khối O không cần xoay
        var rot = new Vector2Int[4];
        for (int i = 0; i < 4; i++) rot[i] = new Vector2Int(-cur[i].y, cur[i].x);

        // Thử đẩy tường (wall kick) đơn giản
        int[] kicks = { 0, 1, -1, 2, -2 };
        foreach (int k in kicks)
        {
            var np = pos + new Vector2Int(k, 0);
            if (Fits(rot, np)) { cur = rot; pos = np; Render(); return; }
        }
    }

    void HardDrop()
    {
        int dropped = 0;
        while (Fits(cur, pos + Vector2Int.down)) { pos += Vector2Int.down; dropped++; }
        score += dropped * 2;
        LockPiece();
    }

    void LockPiece()
    {
        foreach (var c in cur)
        {
            int x = pos.x + c.x, y = pos.y + c.y;
            if (y >= H) { gameOver = true; continue; }
            grid[x, y] = curType + 1;
        }
        ClearLines();
        fallTimer = 0;
        if (!gameOver) Spawn(); else Render();
    }

    void ClearLines()
    {
        int cleared = 0;
        int y = 0;
        while (y < H)
        {
            bool full = true;
            for (int x = 0; x < W; x++) if (grid[x, y] == 0) { full = false; break; }

            if (full)
            {
                for (int yy = y; yy < H - 1; yy++)
                    for (int x = 0; x < W; x++) grid[x, yy] = grid[x, yy + 1];
                for (int x = 0; x < W; x++) grid[x, H - 1] = 0;
                cleared++;
            }
            else y++;
        }

        if (cleared > 0)
        {
            int[] pts = { 0, 100, 300, 500, 800 };
            score += pts[cleared] * level;
            lines += cleared;
            level = lines / 10 + 1;
            fallDelay = Mathf.Max(0.08f, 0.8f - (level - 1) * 0.07f);
        }
    }

    void Render()
    {
        for (int x = 0; x < W; x++)
            for (int y = 0; y < H; y++)
                cells[x, y].color = grid[x, y] == 0 ? new Color(0.12f, 0.12f, 0.14f) : Colors[grid[x, y]];

        if (gameOver) return;
        foreach (var c in cur)
        {
            int x = pos.x + c.x, y = pos.y + c.y;
            if (x >= 0 && x < W && y >= 0 && y < H) cells[x, y].color = Colors[curType + 1];
        }
    }

    void Restart()
    {
        grid = new int[W, H];
        score = 0; lines = 0; level = 1; fallDelay = 0.8f; fallTimer = 0;
        gameOver = false;
        nextType = Random.Range(0, 7);
        Spawn();
    }

    void OnGUI()
    {
        var style = new GUIStyle(GUI.skin.label) { fontSize = 24, fontStyle = FontStyle.Bold };
        style.normal.textColor = Color.white;
        GUI.Label(new Rect(20, 20, 320, 40), "Điểm: " + score, style);
        GUI.Label(new Rect(20, 55, 320, 40), "Dòng: " + lines, style);
        GUI.Label(new Rect(20, 90, 320, 40), "Cấp: " + level, style);
        GUI.Label(new Rect(20, 125, 320, 40), "Tiếp theo: " + Names[nextType], style);
        if (gameOver)
        {
            style.fontSize = 36;
            style.normal.textColor = Color.red;
            GUI.Label(new Rect(20, 180, 500, 60), "GAME OVER - nhấn R", style);
        }
    }
}
